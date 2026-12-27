using System.Buffers;
using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text.Json;

namespace Framework.Social;

/// <summary>
///     Non-blocking Discord IPC client over named pipes or Unix sockets.
/// </summary>
public sealed class DiscordIpcClient : IDisposable
{
    private const int HeaderSize = 8;
    private const int OpcodeSize = 4;
    private const int InitialPayloadBufferSize = 4096;
    private const int MaxPayloadSize = 1024 * 1024;
    private const int ReconnectDelayMilliseconds = 5000;
    private const int PipeConnectTimeoutMilliseconds = 50;
    private const int DisposeWriteTimeoutMilliseconds = 100;
    private const int DisposeTaskTimeoutMilliseconds = 500;
    private const int UnixSocketSlotCount = 10;
    private const int DefaultBufferCapacity = 2048;

    private static readonly string[] WindowsPipeNames =
    [
        "discord-ipc-0", "discord-ipc-1", "discord-ipc-2", "discord-ipc-3", "discord-ipc-4",
        "discord-ipc-5", "discord-ipc-6", "discord-ipc-7", "discord-ipc-8", "discord-ipc-9"
    ];

    private static readonly string[] WindowsPipePaths =
    [
        @"\\.\pipe\discord-ipc-0", @"\\.\pipe\discord-ipc-1", @"\\.\pipe\discord-ipc-2", @"\\.\pipe\discord-ipc-3",
        @"\\.\pipe\discord-ipc-4",
        @"\\.\pipe\discord-ipc-5", @"\\.\pipe\discord-ipc-6", @"\\.\pipe\discord-ipc-7", @"\\.\pipe\discord-ipc-8",
        @"\\.\pipe\discord-ipc-9"
    ];

    private readonly string _applicationId;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private readonly ArrayBufferWriter<byte> _jsonBuffer = new(DefaultBufferCapacity);
    private readonly Utf8JsonWriter _jsonWriter;
    private readonly SemaphoreSlim _presenceSignal = new(0, 1);
    private readonly int _processId;
    private readonly Task _runTask;
    private readonly Lock _sync = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private DiscordPresence _currentPresence;
    private int _disposed;
    private bool _hasPendingPresence;
    private bool _isReady;
    private int _nonce;
    private Stream? _stream;

    public DiscordIpcClient(string applicationId)
    {
        _applicationId = applicationId;
        _processId = Environment.ProcessId;
        _jsonWriter = new Utf8JsonWriter(_jsonBuffer);
        _runTask = Task.Run(() => RunAsync(_cancellationTokenSource.Token));
    }

    public bool IsConnected
    {
        get
        {
            lock (_sync)
            {
                return _isReady && _stream is not null;
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

        _cancellationTokenSource.Cancel();

        lock (_sync)
        {
            if (_isReady && _stream is not null && _writeLock.Wait(DisposeWriteTimeoutMilliseconds))
                try
                {
                    DiscordPayloadWriter.WriteActivityFrame(
                        _stream, _jsonBuffer, _jsonWriter, default, _processId, ++_nonce);
                }
                catch (Exception exception)
                {
                    _ = exception;
                }
                finally
                {
                    _writeLock.Release();
                }

            CloseStreamLocked();
        }

        try
        {
            _runTask.Wait(DisposeTaskTimeoutMilliseconds);
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        if (!_runTask.IsCompleted) return;
        _jsonWriter.Dispose();
        _presenceSignal.Dispose();
        _writeLock.Dispose();
        _cancellationTokenSource.Dispose();
    }

    public void SetPresence(in DiscordPresence presence)
    {
        lock (_sync)
        {
            if (Volatile.Read(ref _disposed) != 0) return;

            _currentPresence = presence;
            _hasPendingPresence = true;
            if (_presenceSignal.CurrentCount == 0)
                _presenceSignal.Release();
        }
    }

    public void ClearPresence() => SetPresence(default);

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var headerBuffer = new byte[HeaderSize];
        var payloadBuffer = new byte[InitialPayloadBufferSize];

        while (!cancellationToken.IsCancellationRequested)
        {
            Stream? stream = null;
            CancellationTokenSource? connectionCts = null;
            Task? writerTask = null;
            try
            {
                stream = await ConnectAsync(cancellationToken).ConfigureAwait(false);
                if (stream is null)
                {
                    await Task.Delay(ReconnectDelayMilliseconds, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (cancellationToken.IsCancellationRequested) break;

                lock (_sync)
                {
                    if (Volatile.Read(ref _disposed) != 0) break;
                    _stream = stream;
                    _isReady = false;
                }

                connectionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                CancellationToken connectionToken = connectionCts.Token;

                await SendHandshakeAsync(stream, connectionToken).ConfigureAwait(false);

                while (!connectionToken.IsCancellationRequested)
                {
                    Memory<byte> buffer = headerBuffer.AsMemory(0, HeaderSize);
                    await stream.ReadExactlyAsync(buffer, connectionToken).ConfigureAwait(false);

                    Span<byte> opcodeSource = headerBuffer.AsSpan(0, OpcodeSize);
                    var opcode = (DiscordOpcode)BinaryPrimitives.ReadInt32LittleEndian(opcodeSource);
                    Span<byte> lengthSource = headerBuffer.AsSpan(OpcodeSize, OpcodeSize);
                    int length = BinaryPrimitives.ReadInt32LittleEndian(lengthSource);

                    if (length is < 0 or > MaxPayloadSize) break;

                    if (length > payloadBuffer.Length)
                        Array.Resize(ref payloadBuffer, Math.Max(payloadBuffer.Length * 2, length));

                    if (length > 0)
                        await stream.ReadExactlyAsync(payloadBuffer.AsMemory(0, length), connectionToken)
                            .ConfigureAwait(false);

                    if (opcode == DiscordOpcode.Close) break;

                    switch (opcode)
                    {
                        case DiscordOpcode.Ping:
                            await SendPongAsync(stream, payloadBuffer.AsMemory(0, length), connectionToken)
                                .ConfigureAwait(false);
                            break;
                        case DiscordOpcode.Frame:
                        {
                            MarkReady();
                            writerTask ??= WritePendingLoopAsync(stream, connectionCts, connectionToken);
                            break;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (cancellationToken.IsCancellationRequested) break;
            }
            catch (Exception exception)
            {
                _ = exception;
            }
            finally
            {
                await CleanupConnectionAsync(stream, connectionCts, writerTask).ConfigureAwait(false);
            }

            if (cancellationToken.IsCancellationRequested) continue;
            try
            {
                await Task.Delay(ReconnectDelayMilliseconds, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private void MarkReady()
    {
        lock (_sync)
        {
            if (_isReady) return;
            _isReady = true;
            if (_hasPendingPresence && _presenceSignal.CurrentCount == 0)
                _presenceSignal.Release();
        }
    }

    private async Task CleanupConnectionAsync(
        Stream? stream, CancellationTokenSource? connectionCts, Task? writerTask)
    {
        if (connectionCts is not null)
            try
            {
                await connectionCts.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
            }

        lock (_sync)
        {
            _isReady = false;
            _stream = null;
        }

        if (stream is not null)
            try
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _ = exception;
            }

        if (writerTask is not null)
            try
            {
                await writerTask.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                _ = exception;
            }

        connectionCts?.Dispose();
    }

    private async Task SendHandshakeAsync(Stream stream, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DiscordPayloadWriter.WriteHandshakeJson(_jsonBuffer, _jsonWriter, _applicationId);
            await DiscordPayloadWriter.WriteFrameAsync(
                    stream, DiscordOpcode.Handshake, _jsonBuffer.WrittenMemory, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task SendPongAsync(
        Stream stream, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await DiscordPayloadWriter.WriteFrameAsync(
                stream, DiscordOpcode.Pong, payload, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task WritePendingLoopAsync(
        Stream stream, CancellationTokenSource connectionCts, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await _presenceSignal.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            DiscordPresence presence;
            int nonce;
            lock (_sync)
            {
                if (!_isReady || !_hasPendingPresence || !ReferenceEquals(_stream, stream)) continue;

                presence = _currentPresence;
                nonce = ++_nonce;
                _hasPendingPresence = false;
            }

            try
            {
                await _writeLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    DiscordPayloadWriter.WriteActivityJson(
                        _jsonBuffer, _jsonWriter, in presence, _processId, nonce);
                    await DiscordPayloadWriter.WriteFrameAsync(
                            stream, DiscordOpcode.Frame, _jsonBuffer.WrittenMemory, cancellationToken)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _writeLock.Release();
                }
            }
            catch (OperationCanceledException)
            {
                RestorePendingPresence();
                break;
            }
            catch (Exception exception)
            {
                _ = exception;
                RestorePendingPresence();
                try
                {
                    await connectionCts.CancelAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                }

                break;
            }
        }
    }

    private void RestorePendingPresence()
    {
        lock (_sync)
        {
            if (Volatile.Read(ref _disposed) == 0)
                _hasPendingPresence = true;
        }
    }

    private static async Task<Stream?> ConnectAsync(CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            for (var i = 0; i < WindowsPipePaths.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!File.Exists(WindowsPipePaths[i])) continue;

                var pipe = new NamedPipeClientStream(".", WindowsPipeNames[i], PipeDirection.InOut,
                    PipeOptions.Asynchronous);
                try
                {
                    await pipe.ConnectAsync(PipeConnectTimeoutMilliseconds, cancellationToken).ConfigureAwait(false);
                    return pipe;
                }
                catch (Exception exception)
                {
                    _ = exception;
                    await pipe.DisposeAsync().ConfigureAwait(false);
                }
            }

            return null;
        }

        for (var i = 0; i < UnixSocketSlotCount; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? path = GetUnixSocketPath(i);
            if (path is null || !File.Exists(path)) continue;

            Socket? socket = null;
            try
            {
                socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                var endpoint = new UnixDomainSocketEndPoint(path);
                await socket.ConnectAsync(endpoint, cancellationToken).ConfigureAwait(false);
                var networkStream = new NetworkStream(socket, true);
                socket = null;
                return networkStream;
            }
            catch (Exception exception)
            {
                _ = exception;
                socket?.Dispose();
            }
        }

        return null;
    }

    private static string? GetUnixSocketPath(int index)
    {
        var pipeName = $"discord-ipc-{index}";
        Span<string?> searchDirectories =
        [
            Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR"),
            Environment.GetEnvironmentVariable("TMPDIR"),
            Environment.GetEnvironmentVariable("TMP"),
            Environment.GetEnvironmentVariable("TEMP"),
            "/tmp"
        ];

        Span<string?> prefixes =
        [
            null,
            "app/com.discordapp.Discord",
            "snap.discord",
            ".flatpak/dev.vencord.Vesktop/xdg-run"
        ];

        foreach (string? directory in searchDirectories)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) continue;

            foreach (string? prefix in prefixes)
            {
                string fullPath = prefix is null
                    ? Path.Combine(directory, pipeName)
                    : Path.Combine(directory, prefix, pipeName);

                if (File.Exists(fullPath)) return fullPath;
            }
        }

        return null;
    }

    private void CloseStreamLocked()
    {
        _isReady = false;
        if (_stream is null) return;

        try
        {
            _stream.Dispose();
        }
        catch (Exception exception)
        {
            _ = exception;
        }

        _stream = null;
    }
}
