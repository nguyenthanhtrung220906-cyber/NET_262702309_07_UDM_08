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

    public static Task WriteFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken = default)
    {
        return WriteFrameAsync(stream, payload, ProtocolConstants.WriteTimeout, cancellationToken);
    }

    public static async Task WriteFrameAsync(
        Stream stream,
        ReadOnlyMemory<byte> payload,
        TimeSpan writeTimeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateTimeout(writeTimeout, nameof(writeTimeout));
        cancellationToken.ThrowIfCancellationRequested();

        byte[] frame = EncodeFrame(payload.Span);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(writeTimeout);

        try
        {
            await stream.WriteAsync(frame.AsMemory(), timeoutCts.Token).ConfigureAwait(false);
            await stream.FlushAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException ex)
            when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Timed out after {writeTimeout.TotalSeconds:0.###}s while writing frame.",
                ex);
        }
    }

    public static Task WritePacketAsync(
        Stream stream,
        Packet packet,
        CancellationToken cancellationToken = default)
    {
        return WritePacketAsync(stream, packet, ProtocolConstants.WriteTimeout, cancellationToken);
    }

    public static Task WritePacketAsync(
        Stream stream,
        Packet packet,
        TimeSpan writeTimeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(packet);
        ValidateTimeout(writeTimeout, nameof(writeTimeout));
        cancellationToken.ThrowIfCancellationRequested();

        byte[] payload = PacketSerializer.Serialize(packet);
        return WriteFrameAsync(stream, payload, writeTimeout, cancellationToken);
    }

    public static Task<byte[]?> ReadFrameAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        return ReadFrameAsync(stream, ProtocolConstants.FrameCompletionTimeout, cancellationToken);
    }

    public static async Task<byte[]?> ReadFrameAsync(
        Stream stream,
        TimeSpan frameCompletionTimeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ValidateTimeout(frameCompletionTimeout, nameof(frameCompletionTimeout));
        cancellationToken.ThrowIfCancellationRequested();

        byte[] header = new byte[ProtocolConstants.HeaderSize];

        int firstRead = await stream
            .ReadAsync(header.AsMemory(0, ProtocolConstants.HeaderSize), cancellationToken)
            .ConfigureAwait(false);

        if (firstRead == 0)
        {
            return null;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(frameCompletionTimeout);

        try
        {
            if (firstRead < ProtocolConstants.HeaderSize)
            {
                await ReadExactAsync(
                    stream,
                    header.AsMemory(firstRead, ProtocolConstants.HeaderSize - firstRead),
                    "frame header",
                    timeoutCts.Token).ConfigureAwait(false);
            }

            int payloadLength = DecodePayloadLength(header);

            byte[] payload = new byte[payloadLength];
            await ReadExactAsync(
                stream,
                payload.AsMemory(),
                "frame payload",
                timeoutCts.Token).ConfigureAwait(false);

            return payload;
        }
        catch (OperationCanceledException ex)
            when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Timed out after {frameCompletionTimeout.TotalSeconds:0.###}s while completing frame read.",
                ex);
        }
    }

    public static Task<Packet?> ReadPacketAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        return ReadPacketAsync(stream, ProtocolConstants.FrameCompletionTimeout, cancellationToken);
    }

    public static async Task<Packet?> ReadPacketAsync(
        Stream stream,
        TimeSpan frameCompletionTimeout,
        CancellationToken cancellationToken = default)
    {
        byte[]? payload = await ReadFrameAsync(stream, frameCompletionTimeout, cancellationToken)
            .ConfigureAwait(false);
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

    private static void ValidateTimeout(TimeSpan timeout, string paramName)
    {
        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                timeout,
                "Timeout must be greater than zero.");
        }
    }
}