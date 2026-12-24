using System.Buffers.Binary;
using Chat.Shared.Serialization;
namespace Chat.Shared.Protocol;

public static class FrameCodec
{
    public static byte[] EncodeFrame(ReadOnlySpan<byte> payload)
    {
        ValidatePayloadLengthForWrite(payload.Length, nameof(payload));

        byte[] frame = new byte[ProtocolConstants.HeaderSize + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(
            frame.AsSpan(0, ProtocolConstants.HeaderSize),
            payload.Length);
        payload.CopyTo(frame.AsSpan(ProtocolConstants.HeaderSize));

        return frame;
    }

    public static int DecodePayloadLength(ReadOnlySpan<byte> header)
    {
        if (header.Length != ProtocolConstants.HeaderSize)
        {
            throw new ArgumentException(
                $"Frame header must be exactly {ProtocolConstants.HeaderSize} bytes.",
                nameof(header));
        }

        int payloadLength = BinaryPrimitives.ReadInt32BigEndian(header);
        ValidatePayloadLengthForRead(payloadLength);
        return payloadLength;
    }

    public static async Task WriteFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        byte[] frame = EncodeFrame(payload.Span);
        await stream.WriteAsync(frame.AsMemory(), cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static Task WritePacketAsync(
        Stream stream,
        Packet packet,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(packet);
        cancellationToken.ThrowIfCancellationRequested();

        byte[] payload = PacketSerializer.Serialize(packet);
        return WriteFrameAsync(stream, payload, cancellationToken);
    }

    public static async Task<byte[]?> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        byte[] header = new byte[ProtocolConstants.HeaderSize];

        int firstRead = await stream
            .ReadAsync(header.AsMemory(0, ProtocolConstants.HeaderSize), cancellationToken)
            .ConfigureAwait(false);

        if (firstRead == 0)
        {
            return null;
        }

        if (firstRead < ProtocolConstants.HeaderSize)
        {
            await ReadExactAsync(
                stream,
                header.AsMemory(firstRead, ProtocolConstants.HeaderSize - firstRead),
                "frame header",
                cancellationToken).ConfigureAwait(false);
        }

        int payloadLength = DecodePayloadLength(header);

        byte[] payload = new byte[payloadLength];
        await ReadExactAsync(
            stream,
            payload.AsMemory(),
            "frame payload",
            cancellationToken).ConfigureAwait(false);

        return payload;
    }

    public static async Task<Packet?> ReadPacketAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        byte[]? payload = await ReadFrameAsync(stream, cancellationToken).ConfigureAwait(false);
        if (payload is null)
        {
            return null;
        }

        return PacketSerializer.Deserialize(payload);
    }

    private static async Task ReadExactAsync(
        Stream stream,
        Memory<byte> buffer,
        string segmentName,
        CancellationToken cancellationToken)
    {
        int totalRead = 0;

        while (totalRead < buffer.Length)
        {
            int bytesRead = await stream
                .ReadAsync(buffer.Slice(totalRead), cancellationToken)
                .ConfigureAwait(false);

            if (bytesRead == 0)
            {
                throw new EndOfStreamException(
                    $"Unexpected EOF while reading {segmentName} (received {totalRead} of {buffer.Length} remaining bytes).");
            }

            totalRead += bytesRead;
        }
    }

    private static void ValidatePayloadLengthForWrite(int payloadLength, string paramName)
    {
        if (payloadLength < ProtocolConstants.MinPayloadSize
            || payloadLength > ProtocolConstants.MaxPayloadSize)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                payloadLength,
                $"Payload length must be between {ProtocolConstants.MinPayloadSize} and {ProtocolConstants.MaxPayloadSize} bytes.");
        }
    }

    private static void ValidatePayloadLengthForRead(int payloadLength)
    {
        if (payloadLength < ProtocolConstants.MinPayloadSize
            || payloadLength > ProtocolConstants.MaxPayloadSize)
        {
            throw new InvalidDataException(
                $"Invalid frame payload length {payloadLength}. Allowed range is {ProtocolConstants.MinPayloadSize}..{ProtocolConstants.MaxPayloadSize} bytes.");
        }
    }
}