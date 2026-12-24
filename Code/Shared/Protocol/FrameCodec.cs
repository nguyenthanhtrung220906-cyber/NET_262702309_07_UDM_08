using System.Buffers.Binary;
using Chat.Shared.Serialization;

namespace Chat.Shared.Protocol;

// Co che giai ma frame: 4 byte header big-endian + payload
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
}