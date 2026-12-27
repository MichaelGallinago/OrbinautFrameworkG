using Framework.Utilities;
using Godot;
using Environment = System.Environment;
using FileAccess = System.IO.FileAccess;

namespace Framework.Save;

/// <summary>
///     Provides synchronised local and web storage operations for save files and configuration data.
/// </summary>
public static class SaveStorage
{
    private const string WebStoragePrefix = "orbinaut_";
    private const int IoRetryCount = 5;
    private const int IoRetryDelayMilliseconds = 20;

    private static readonly Lock FileLock = new();
    private static readonly Lock WriteQueueLock = new();
    private static readonly Queue<(FilePaths Paths, byte[] Content)> PendingWrites = new();
    private static readonly ManualResetEventSlim IdleEvent = new(true);

    private static bool _workerScheduled;
    private static string? _userDataDirectory;
    private static string? _gameDirectory;

    public static void WriteFile(string fileName, byte[] content)
    {
        FilePaths paths = GetPaths(fileName);

        if (PlatformInfo.IsWebPlatform)
        {
            WriteToPath(paths.UserPath, content);
            WriteWebStorage(fileName, content);
            return;
        }

        lock (WriteQueueLock)
        {
            PendingWrites.Enqueue((paths, content));
            IdleEvent.Reset();
            if (_workerScheduled) return;

            _workerScheduled = true;
            ThreadPool.QueueUserWorkItem(_ => DrainWrites());
        }
    }

    public static bool TryReadFile(string fileName, out byte[] content)
    {
        IdleEvent.Wait();

        lock (FileLock)
        {
            content = [];
            FilePaths paths = GetPaths(fileName);

            if (PlatformInfo.IsWebPlatform && TryReadWebStorage(fileName, out content))
            {
                WriteToPath(paths.UserPath, content);
                return true;
            }

            bool hasUser = File.Exists(paths.UserPath);
            bool hasGame = paths.GamePath.Length > 0 && File.Exists(paths.GamePath);
            if (!hasUser && !hasGame) return false;

            string readPath = SelectReadPath(paths, hasUser, hasGame);
            if (!TryReadBytes(readPath, out content)) return false;

            RefreshOtherCopies(paths, hasUser, hasGame, readPath, content);
            return true;
        }
    }

    public static void DeleteFile(string fileName)
    {
        IdleEvent.Wait();

        lock (FileLock)
        {
            if (PlatformInfo.IsWebPlatform)
                DeleteWebStorage(fileName);

            FilePaths paths = GetPaths(fileName);
            DeletePath(paths.UserPath);
            if (paths.GamePath.Length > 0)
                DeletePath(paths.GamePath);
        }
    }

    public static void Flush() => IdleEvent.Wait();

    public static string GetGameDirectory()
    {
        string? cached = _gameDirectory;
        if (!string.IsNullOrEmpty(cached)) return cached;

        string dir = ResolveGameDirectory(OS.GetExecutablePath());
        if (!string.IsNullOrEmpty(dir)) _gameDirectory = dir;
        return dir;
    }

    public static string ResolveGameDirectory(string? executablePath) => IsDotnetHost(executablePath)
        ? Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)
        : Path.GetDirectoryName(executablePath) ?? string.Empty;

    private static void DrainWrites()
    {
        try
        {
            while (true)
            {
                FilePaths paths;
                byte[] content;
                lock (WriteQueueLock)
                {
                    if (!PendingWrites.TryDequeue(out (FilePaths Paths, byte[] Content) item))
                    {
                        _workerScheduled = false;
                        IdleEvent.Set();
                        return;
                    }

                    paths = item.Paths;
                    content = item.Content;
                }

                lock (FileLock)
                {
                    WriteToPath(paths.UserPath, content);

                    if (paths.GamePath.Length > 0)
                        WriteToPath(paths.GamePath, content);
                }
            }
        }
        finally
        {
            lock (WriteQueueLock)
            {
                if (_workerScheduled)
                {
                    _workerScheduled = false;
                    IdleEvent.Set();
                }
            }
        }
    }

    private static string SelectReadPath(FilePaths paths, bool hasUser, bool hasGame)
    {
        if (!hasUser || !hasGame) return hasUser ? paths.UserPath : paths.GamePath;
        DateTime userTime = File.GetLastWriteTimeUtc(paths.UserPath);
        DateTime gameTime = File.GetLastWriteTimeUtc(paths.GamePath);
        return gameTime > userTime ? paths.GamePath : paths.UserPath;
    }

    private static void EnsureDirectory(string path)
    {
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
    }

    private static void WriteWebStorage(string fileName, byte[] content)
    {
        try
        {
            string base64 = Convert.ToBase64String(content);
            JavaScriptBridge.Eval(
                $"try {{ localStorage.setItem('{WebStoragePrefix}{fileName}', '{base64}'); }} catch (e) {{}}");
            JavaScriptBridge.ForceFsSync();
        }
        catch (Exception e)
        {
            GD.PushWarning($"SaveSystem: could not write web storage for '{fileName}': {e}");
        }
    }

    private static bool TryReadWebStorage(string fileName, out byte[] content)
    {
        content = [];
        try
        {
            Variant result =
                JavaScriptBridge.Eval(
                    $"try {{ localStorage.getItem('{WebStoragePrefix}{fileName}') }} catch (e) {{ null; }}");
            if (result.VariantType == Variant.Type.String && result.AsString() is { Length: > 0 } base64)
            {
                content = Convert.FromBase64String(base64);
                return true;
            }
        }
        catch (Exception e)
        {
            GD.PushWarning($"SaveSystem: could not read web storage for '{fileName}': {e}");
        }

        return false;
    }

    private static void DeleteWebStorage(string fileName)
    {
        try
        {
            var code = $"try {{ localStorage.removeItem('{WebStoragePrefix}{fileName}'); }} catch (e) {{}}";
            JavaScriptBridge.Eval(code);
            JavaScriptBridge.ForceFsSync();
        }
        catch (Exception e)
        {
            GD.PushWarning($"SaveSystem: could not delete web storage for '{fileName}': {e}");
        }
    }

    private static FilePaths GetPaths(string fileName)
    {
        string userPath = Path.Combine(GetUserDataDirectory(), fileName);
        string gamePath = PlatformInfo.IsDesktopPlatform
            ? Path.Combine(GetGameDirectory(), fileName)
            : string.Empty;

        return new FilePaths(userPath, gamePath);
    }

    private static string GetUserDataDirectory()
    {
        string? cached = _userDataDirectory;
        if (!string.IsNullOrEmpty(cached)) return cached;

        string dir = OS.GetUserDataDir();
        if (!string.IsNullOrEmpty(dir)) _userDataDirectory = dir;
        return dir;
    }

    private static bool IsDotnetHost(string? executablePath)
    {
        if (string.IsNullOrEmpty(executablePath)) return true;

        string fileName = Path.GetFileNameWithoutExtension(executablePath);
        return fileName.Equals("dotnet", StringComparison.OrdinalIgnoreCase);
    }

    private static void RefreshOtherCopies(
        FilePaths paths, bool hasUser, bool hasGame, string readPath, byte[] content)
    {
        if (hasUser && readPath != paths.UserPath)
            WriteIfChanged(paths.UserPath, content);

        if (hasGame && readPath != paths.GamePath)
            WriteIfChanged(paths.GamePath, content);
    }

    private static void WriteIfChanged(string path, byte[] content)
    {
        if (TryReadBytes(path, out byte[] existing) && existing.AsSpan().SequenceEqual(content)) return;

        WriteToPath(path, content);
    }

    private static bool TryReadBytes(string path, out byte[] content)
    {
        content = [];
        for (var attempt = 0; attempt < IoRetryCount; attempt++)
            try
            {
                using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                var length = (int)stream.Length;
                var buffer = new byte[length];
                stream.ReadExactly(buffer);
                content = buffer;
                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
            catch (IOException) when (attempt + 1 < IoRetryCount)
            {
                Thread.Sleep(IoRetryDelayMilliseconds);
            }
            catch (UnauthorizedAccessException) when (attempt + 1 < IoRetryCount)
            {
                Thread.Sleep(IoRetryDelayMilliseconds);
            }
            catch (Exception e)
            {
                GD.PushWarning($"SaveSystem: could not read '{path}': {e}");
                return false;
            }

        return false;
    }

    private static void WriteToPath(string path, byte[] content)
    {
        var temporaryPath = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            EnsureDirectory(path);
            File.WriteAllBytes(temporaryPath, content);

            for (var attempt = 0; attempt < IoRetryCount; attempt++)
                try
                {
                    File.Move(temporaryPath, path, true);
                    return;
                }
                catch (IOException) when (attempt + 1 < IoRetryCount)
                {
                    Thread.Sleep(IoRetryDelayMilliseconds);
                }
                catch (UnauthorizedAccessException) when (attempt + 1 < IoRetryCount)
                {
                    Thread.Sleep(IoRetryDelayMilliseconds);
                }
        }
        catch (Exception e)
        {
            GD.PushWarning($"SaveSystem: could not write '{path}': {e}");
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static void DeletePath(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception e)
        {
            GD.PushWarning($"SaveSystem: could not delete '{path}': {e}");
        }
    }

    private readonly record struct FilePaths(string UserPath, string GamePath);
}
