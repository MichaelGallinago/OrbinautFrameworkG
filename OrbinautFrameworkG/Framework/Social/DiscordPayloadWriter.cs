using System.Buffers;
using System.Buffers.Binary;
using System.Text.Json;

namespace Framework.Social;

public static class DiscordPayloadWriter
{
    private const int HeaderSize = 8;
    private const int OpcodeSize = 4;
    private const int DefaultPartyMax = 4;
    private const int NonceBufferLength = 16;
    private const string SetActivityCommand = "SET_ACTIVITY";
    private const string PartyId = "orbinaut_party";
    private const string FallbackNonce = "1";

    public static void WriteHandshakeJson(
        ArrayBufferWriter<byte> buffer, Utf8JsonWriter jsonWriter, string applicationId)
    {
        buffer.Clear();
        jsonWriter.Reset(buffer);

        jsonWriter.WriteStartObject();
        jsonWriter.WriteNumber("v", 1);
        jsonWriter.WriteString("client_id", applicationId);
        jsonWriter.WriteEndObject();
        jsonWriter.Flush();
    }

    public static void WriteActivityJson(
        ArrayBufferWriter<byte> buffer,
        Utf8JsonWriter jsonWriter,
        in DiscordPresence presence,
        int processId,
        int nonce)
    {
        buffer.Clear();
        jsonWriter.Reset(buffer);

        jsonWriter.WriteStartObject();
        jsonWriter.WriteString("cmd", SetActivityCommand);

        jsonWriter.WriteStartObject("args");
        jsonWriter.WriteNumber("pid", processId);

        if (presence.IsEmpty)
            jsonWriter.WriteNull("activity");
        else
            WriteActivityObject(jsonWriter, in presence);

        jsonWriter.WriteEndObject();

        Span<char> nonceChars = stackalloc char[NonceBufferLength];
        if (nonce.TryFormat(nonceChars, out int charsWritten))
            jsonWriter.WriteString("nonce", nonceChars[..charsWritten]);
        else
            jsonWriter.WriteString("nonce", FallbackNonce);

        jsonWriter.WriteEndObject();
        jsonWriter.Flush();
    }

    public static async ValueTask WriteFrameAsync(
        Stream stream, DiscordOpcode opcode, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderSize];
        WriteHeader(header, opcode, payload.Length);
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        if (!payload.IsEmpty)
            await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static void WriteHandshakeFrame(
        Stream stream, ArrayBufferWriter<byte> buffer, Utf8JsonWriter jsonWriter, string applicationId)
    {
        WriteHandshakeJson(buffer, jsonWriter, applicationId);
        WriteFrame(stream, DiscordOpcode.Handshake, buffer.WrittenSpan);
    }

    public static void WriteActivityFrame(
        Stream stream,
        ArrayBufferWriter<byte> buffer,
        Utf8JsonWriter jsonWriter,
        in DiscordPresence presence,
        int processId,
        int nonce)
    {
        WriteActivityJson(buffer, jsonWriter, in presence, processId, nonce);
        WriteFrame(stream, DiscordOpcode.Frame, buffer.WrittenSpan);
    }

    private static void WriteFrame(Stream stream, DiscordOpcode opcode, ReadOnlySpan<byte> payload)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        WriteHeader(header, opcode, payload.Length);
        stream.Write(header);
        if (!payload.IsEmpty) stream.Write(payload);
        stream.Flush();
    }

    private static void WriteActivityObject(Utf8JsonWriter jsonWriter, in DiscordPresence presence)
    {
        jsonWriter.WriteStartObject("activity");

        if (!string.IsNullOrEmpty(presence.State)) jsonWriter.WriteString("state", presence.State);

        if (!string.IsNullOrEmpty(presence.Details)) jsonWriter.WriteString("details", presence.Details);

        if (presence.StartTimestamp > 0)
        {
            jsonWriter.WriteStartObject("timestamps");
            jsonWriter.WriteNumber("start", presence.StartTimestamp);
            jsonWriter.WriteEndObject();
        }

        WriteAssets(jsonWriter, in presence);
        WriteParty(jsonWriter, in presence);

        jsonWriter.WriteEndObject();
    }

    private static void WriteAssets(Utf8JsonWriter jsonWriter, in DiscordPresence presence)
    {
        bool hasLarge = !string.IsNullOrEmpty(presence.LargeImageKey);
        bool hasSmall = !string.IsNullOrEmpty(presence.SmallImageKey);
        if (!hasLarge && !hasSmall) return;

        jsonWriter.WriteStartObject("assets");

        if (hasLarge)
        {
            jsonWriter.WriteString("large_image", presence.LargeImageKey);
            if (!string.IsNullOrEmpty(presence.LargeImageText))
                jsonWriter.WriteString("large_text", presence.LargeImageText);
        }

        if (hasSmall)
        {
            jsonWriter.WriteString("small_image", presence.SmallImageKey);
            if (!string.IsNullOrEmpty(presence.SmallImageText))
                jsonWriter.WriteString("small_text", presence.SmallImageText);
        }

        jsonWriter.WriteEndObject();
    }

    private static void WriteParty(Utf8JsonWriter jsonWriter, in DiscordPresence presence)
    {
        if (presence.PartySize <= 1) return;

        jsonWriter.WriteStartObject("party");
        jsonWriter.WriteString("id", PartyId);
        jsonWriter.WriteStartArray("size");
        jsonWriter.WriteNumberValue(presence.PartySize);
        jsonWriter.WriteNumberValue(presence.PartyMax > 0 ? presence.PartyMax : DefaultPartyMax);
        jsonWriter.WriteEndArray();
        jsonWriter.WriteEndObject();
    }

    private static void WriteHeader(Span<byte> header, DiscordOpcode opcode, int payloadLength)
    {
        BinaryPrimitives.WriteInt32LittleEndian(header[..OpcodeSize], (int)opcode);
        Span<byte> destination = header.Slice(OpcodeSize, OpcodeSize);
        BinaryPrimitives.WriteInt32LittleEndian(destination, payloadLength);
    }
}
