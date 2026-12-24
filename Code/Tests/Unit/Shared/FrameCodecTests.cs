using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;
namespace Chat.Tests.Unit.Shared;

[TestClass]
public sealed class FrameCodecTests
{
    private static readonly Guid SampleRequestId =
        Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid SampleReceiverId =
        Guid.Parse("22222222-2222-4222-8222-222222222222");

    [TestMethod]
    public void EncodeFrame_Writes4ByteBigEndianHeaderFollowedByPayload()
    {
        byte[] payload = new byte[258]; // 0x00000102
        for (int i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)(i % 251);
        }

        byte[] frame = FrameCodec.EncodeFrame(payload);

        Assert.HasCount(ProtocolConstants.HeaderSize + payload.Length, frame);
        Assert.AreEqual((byte)0x00, frame[0]);
        Assert.AreEqual((byte)0x00, frame[1]);
        Assert.AreEqual((byte)0x01, frame[2]);
        Assert.AreEqual((byte)0x02, frame[3]);
        Assert.AreEqual(258, FrameCodec.DecodePayloadLength(frame.AsSpan(0, ProtocolConstants.HeaderSize)));
        CollectionAssert.AreEqual(payload, frame[ProtocolConstants.HeaderSize..]);
    }

    [TestMethod]
    [DataRow(ProtocolConstants.MinPayloadSize)]
    [DataRow(ProtocolConstants.MaxPayloadSize)]
    public async Task WriteAndReadFrameAsync_BoundaryPayloadSizes_RoundTripIntact(int payloadLength)
    {
        byte[] payload = new byte[payloadLength];
        for (int i = 0; i < payload.Length; i++)
        {
            payload[i] = (byte)((i * 31 + 7) & 0xFF);
        }

        using var stream = new MemoryStream();
        await FrameCodec.WriteFrameAsync(stream, payload);

        Assert.AreEqual(ProtocolConstants.HeaderSize + payloadLength, stream.Length);

        stream.Position = 0;
        byte[]? decoded = await FrameCodec.ReadFrameAsync(stream);

        Assert.IsNotNull(decoded);
        Assert.HasCount(payloadLength, decoded);
        CollectionAssert.AreEqual(payload, decoded);
    }

    [TestMethod]
    public async Task ReadFrameAsync_FragmentedOneByteAtATime_ReassemblesCompleteFrame_TC045()
    {
        byte[] expectedPayload = Encoding.UTF8.GetBytes("Xin chào tiếng Việt phân mảnh từng byte \U0001F44B");
        byte[] wireFrame = FrameCodec.EncodeFrame(expectedPayload);

        using var fragmentedStream = new ChunkedReadStream(wireFrame, [1]);

        byte[]? actualPayload = await FrameCodec.ReadFrameAsync(fragmentedStream);

        Assert.IsNotNull(actualPayload);
        CollectionAssert.AreEqual(expectedPayload, actualPayload);

        byte[]? eofResult = await FrameCodec.ReadFrameAsync(fragmentedStream);
        Assert.IsNull(eofResult);
    }

    [TestMethod]
    public async Task ReadPacketAsync_FragmentedIrregularChunks_PreservesUnicodeAndEmoji_TC045()
    {
        const string expectedContent = "Dòng 1: kiểm thử phân mảnh\r\nDòng 2: \U0001F600\U0001F389";
        Packet packet = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = SampleReceiverId,
                Content = expectedContent
            },
            SampleRequestId);

        byte[] wireFrame = FrameCodec.EncodeFrame(PacketSerializer.Serialize(packet));

        // Cat ngang header (2 + 2) va cat lech giua cac chuoi UTF-8 da byte
        using var fragmentedStream = new ChunkedReadStream(wireFrame, [2, 1, 1, 3, 2, 5]);

        Packet? decoded = await FrameCodec.ReadPacketAsync(fragmentedStream);

        Assert.IsNotNull(decoded);
        Assert.AreEqual(MessageType.ChatSend, decoded.Type);
        Assert.AreEqual(SampleRequestId, decoded.RequestId);

        ChatSendRequest dto = PacketSerializer.DeserializePayload<ChatSendRequest>(decoded);
        Assert.AreEqual(SampleReceiverId, dto.ReceiverId);
        Assert.AreEqual(expectedContent, dto.Content);
    }

    [TestMethod]
    public async Task ReadFrameAsync_ConsecutiveFramesInSingleBuffer_PreservesBoundariesWithoutOverread_TC046()
    {
        byte[][] expectedPayloads =
        [
            Encoding.UTF8.GetBytes("frame-1"),
            Encoding.UTF8.GetBytes("frame-2-tiếng-Việt"),
            new byte[] { 0x41 },
            Encoding.UTF8.GetBytes("frame-4-final")
        ];

        using var buffer = new MemoryStream();
        foreach (byte[] payload in expectedPayloads)
        {
            byte[] encoded = FrameCodec.EncodeFrame(payload);
            await buffer.WriteAsync(encoded);
        }

        // Ghi them 3 byte du de chung minh doc 4 frame khong doc lan vao du lieu phia sau
        byte[] trailingSentinel = [0xAA, 0xBB, 0xCC];
        await buffer.WriteAsync(trailingSentinel);

        buffer.Position = 0;

        for (int i = 0; i < expectedPayloads.Length; i++)
        {
            byte[]? actual = await FrameCodec.ReadFrameAsync(buffer);
            Assert.IsNotNull(actual);
            CollectionAssert.AreEqual(expectedPayloads[i], actual);
        }

        Assert.AreEqual(buffer.Length - trailingSentinel.Length, buffer.Position);

        byte[] remaining = new byte[trailingSentinel.Length];
        int bytesRead = await buffer.ReadAsync(remaining);
        Assert.AreEqual(trailingSentinel.Length, bytesRead);
        CollectionAssert.AreEqual(trailingSentinel, remaining);
    }

    [TestMethod]
    public async Task ReadPacketAsync_ConsecutivePackets_DecodesInExactOrder_TC046()
    {
        Packet p1 = PacketSerializer.CreatePacket(
            MessageType.LoginRequest,
            new LoginRequest { Username = "member01", Password = "Password@123" },
            SampleRequestId);
        Packet p2 = PacketSerializer.CreatePacket(
            MessageType.SearchUserRequest,
            new SearchUserRequest { Uid = "000001" },
            Guid.Parse("33333333-3333-4333-8333-333333333333"));
        Packet p3 = PacketSerializer.CreatePacket(
            MessageType.Disconnect,
            new DisconnectPayload());

        using var stream = new MemoryStream();
        await FrameCodec.WritePacketAsync(stream, p1);
        await FrameCodec.WritePacketAsync(stream, p2);
        await FrameCodec.WritePacketAsync(stream, p3);

        stream.Position = 0;

        Packet? r1 = await FrameCodec.ReadPacketAsync(stream);
        Packet? r2 = await FrameCodec.ReadPacketAsync(stream);
        Packet? r3 = await FrameCodec.ReadPacketAsync(stream);
        Packet? r4 = await FrameCodec.ReadPacketAsync(stream);

        Assert.IsNotNull(r1);
        Assert.IsNotNull(r2);
        Assert.IsNotNull(r3);
        Assert.IsNull(r4);

        Assert.AreEqual("member01", PacketSerializer.DeserializePayload<LoginRequest>(r1).Username);
        Assert.AreEqual("000001", PacketSerializer.DeserializePayload<SearchUserRequest>(r2).Uid);
        Assert.AreEqual(MessageType.Disconnect, r3.Type);
    }

    [TestMethod]
    public async Task ReadFrameAndPacketAsync_CleanEofBeforeFirstByte_ReturnsNull_TC050()
    {
        using var emptyForFrame = new MemoryStream();
        Assert.IsNull(await FrameCodec.ReadFrameAsync(emptyForFrame));

        using var emptyForPacket = new MemoryStream();
        Assert.IsNull(await FrameCodec.ReadPacketAsync(emptyForPacket));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(ProtocolConstants.MaxPayloadSize + 1)]
    public void EncodeFrame_OutOfRangePayloadLength_ThrowsArgumentOutOfRangeException_TC048_TC049(int payloadLength)
    {
        byte[] payload = new byte[payloadLength];

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => FrameCodec.EncodeFrame(payload));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(3)]
    [DataRow(5)]
    public void DecodePayloadLength_WrongHeaderByteCount_ThrowsArgumentException(int headerByteCount)
    {
        byte[] header = new byte[headerByteCount];

        Assert.ThrowsExactly<ArgumentException>(() => FrameCodec.DecodePayloadLength(header));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(int.MinValue)]
    [DataRow(ProtocolConstants.MaxPayloadSize + 1)]
    [DataRow(int.MaxValue)]
    public void DecodePayloadLength_OutOfRangeHeaderLength_ThrowsInvalidDataException_TC048_TC049(int declaredLength)
    {
        byte[] header = CreateRawHeader(declaredLength);

        Assert.ThrowsExactly<InvalidDataException>(() => FrameCodec.DecodePayloadLength(header));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(int.MinValue)]
    [DataRow(ProtocolConstants.MaxPayloadSize + 1)]
    [DataRow(int.MaxValue)]
    public async Task ReadFrameAsync_InvalidHeaderLength_RejectsBeforeAllocation_TC048_TC049(int declaredLength)
    {
        byte[] headerOnly = CreateRawHeader(declaredLength);
        using var stream = new MemoryStream(headerOnly);

        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => FrameCodec.ReadFrameAsync(stream));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public async Task ReadFrameAsync_TruncatedHeader_ThrowsEndOfStreamException_TC050(int availableHeaderBytes)
    {
        byte[] partialHeader = CreateRawHeader(16)[..availableHeaderBytes];
        using var stream = new MemoryStream(partialHeader);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameCodec.ReadFrameAsync(stream));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(9)]
    public async Task ReadFrameAsync_TruncatedPayload_ThrowsEndOfStreamException_TC050(int availablePayloadBytes)
    {
        byte[] header = CreateRawHeader(10);
        byte[] partialPayload = new byte[availablePayloadBytes];
        byte[] truncatedFrame = [.. header, .. partialPayload];

        using var stream = new MemoryStream(truncatedFrame);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() => FrameCodec.ReadFrameAsync(stream));
    }

    [TestMethod]
    public async Task ReadFrameAsync_NoIdleTimeoutBeforeFirstByte_SucceedsWhenFrameArrivesLater()
    {
        byte[] expectedPayload = Encoding.UTF8.GetBytes("ready-session-idle-then-send");
        byte[] wireFrame = FrameCodec.EncodeFrame(expectedPayload);

        // Cho byte dau tien lau hon ngan sach hoan tat frame, sau do nhan lien tuc
        using var stream = new DelayedReadStream(
            wireFrame,
            chunkSizes: [1],
            firstReadDelay: TimeSpan.FromMilliseconds(350),
            subsequentReadDelay: TimeSpan.Zero);

        byte[]? actual = await FrameCodec.ReadFrameAsync(
            stream,
            frameCompletionTimeout: TimeSpan.FromMilliseconds(200));

        Assert.IsNotNull(actual);
        CollectionAssert.AreEqual(expectedPayload, actual);
    }

    [TestMethod]
    public async Task ReadFrameAsync_SlowTrickleExceedingSharedCompletionBudget_ThrowsTimeoutException()
    {
        byte[] wireFrame = FrameCodec.EncodeFrame(Encoding.UTF8.GetBytes("0123456789"));

        // Moi lan doc sau chi tre 60ms (< 180ms), nhung tong thoi gian vuot qua ngan sach 180ms
        using var stream = new DelayedReadStream(
            wireFrame,
            chunkSizes: [1],
            firstReadDelay: TimeSpan.Zero,
            subsequentReadDelay: TimeSpan.FromMilliseconds(60));

        await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
            FrameCodec.ReadFrameAsync(stream, frameCompletionTimeout: TimeSpan.FromMilliseconds(180)));
    }

    [TestMethod]
    public async Task WriteFrameAndPacketAsync_SlowDestinationStream_ThrowsTimeoutException()
    {
        using var blockingStream = new BlockingWriteStream();
        byte[] payload = Encoding.UTF8.GetBytes("blocked-write");

        await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
            FrameCodec.WriteFrameAsync(blockingStream, payload, writeTimeout: TimeSpan.FromMilliseconds(150)));

        Packet packet = PacketSerializer.CreatePacket(MessageType.Disconnect, new DisconnectPayload());

        await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
            FrameCodec.WritePacketAsync(blockingStream, packet, writeTimeout: TimeSpan.FromMilliseconds(150)));
    }

    [TestMethod]
    public async Task ReadAndWriteFrameAsync_PreCanceledToken_ThrowsOperationCanceledException()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        using var stream = new MemoryStream(FrameCodec.EncodeFrame(Encoding.UTF8.GetBytes("data")));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            FrameCodec.ReadFrameAsync(stream, TimeSpan.FromSeconds(1), cts.Token));

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            FrameCodec.WriteFrameAsync(stream, Encoding.UTF8.GetBytes("data"), TimeSpan.FromSeconds(1), cts.Token));
    }

    [TestMethod]
    public async Task ReadFrameAsync_ExternalCancellationMidFrame_PreservesOperationCanceledException()
    {
        using var stream = new MidFrameBlockingReadStream(firstByte: 0x00);
        using var cts = new CancellationTokenSource();

        Task<byte[]?> readTask = FrameCodec.ReadFrameAsync(
            stream,
            frameCompletionTimeout: TimeSpan.FromSeconds(5),
            cancellationToken: cts.Token);

        await stream.SecondReadEntered.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => readTask);
    }

    [TestMethod]
    public async Task WriteFrameAsync_ExternalCancellationDuringWrite_PreservesOperationCanceledException()
    {
        using var stream = new BlockingWriteStream();
        using var cts = new CancellationTokenSource();

        Task writeTask = FrameCodec.WriteFrameAsync(
            stream,
            Encoding.UTF8.GetBytes("cancel-me"),
            writeTimeout: TimeSpan.FromSeconds(5),
            cancellationToken: cts.Token);

        await stream.WriteEntered.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => writeTask);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public async Task ReadAndWriteAsync_NonPositiveTimeout_ThrowsArgumentOutOfRangeException(int timeoutMs)
    {
        TimeSpan invalidTimeout = TimeSpan.FromMilliseconds(timeoutMs);
        using var stream = new MemoryStream();
        byte[] payload = Encoding.UTF8.GetBytes("x");
        Packet packet = PacketSerializer.CreatePacket(MessageType.Disconnect, new DisconnectPayload());

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            FrameCodec.ReadFrameAsync(stream, invalidTimeout));

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            FrameCodec.ReadPacketAsync(stream, invalidTimeout));

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            FrameCodec.WriteFrameAsync(stream, payload, invalidTimeout));

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
            FrameCodec.WritePacketAsync(stream, packet, invalidTimeout));
    }

    [TestMethod]
    public async Task ReadAndWriteAsync_NullArguments_ThrowsArgumentNullException()
    {
        using var stream = new MemoryStream();
        byte[] payload = Encoding.UTF8.GetBytes("x");
        Packet packet = PacketSerializer.CreatePacket(MessageType.Disconnect, new DisconnectPayload());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            FrameCodec.ReadFrameAsync(null!));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            FrameCodec.WriteFrameAsync(null!, payload));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            FrameCodec.WritePacketAsync(null!, packet));

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() =>
            FrameCodec.WritePacketAsync(stream, null!));
    }

    [TestMethod]
    public async Task TcpLoopback_WriteAndReadPacketAsync_VietnameseAndEmojiRoundTrip()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        const string content = "Tin nhắn qua TCP thật: tiếng Việt và emoji \U0001F44B\U0001F44D";
        Packet outbound = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = SampleReceiverId,
                Content = content
            },
            SampleRequestId);

        NetworkStream clientStream = client.GetStream();
        NetworkStream serverStream = server.GetStream();

        await FrameCodec.WritePacketAsync(clientStream, outbound, cts.Token);
        Packet? inbound = await FrameCodec.ReadPacketAsync(serverStream, cts.Token);

        Assert.IsNotNull(inbound);
        Assert.AreEqual(MessageType.ChatSend, inbound.Type);
        Assert.AreEqual(SampleRequestId, inbound.RequestId);
        Assert.AreEqual(content, PacketSerializer.DeserializePayload<ChatSendRequest>(inbound).Content);

        // Dong chieu ghi cua client de xac minh EOF sach tren NetworkStream that
        client.Client.Shutdown(SocketShutdown.Send);
        Assert.IsNull(await FrameCodec.ReadPacketAsync(serverStream, cts.Token));
    }

    [TestMethod]
    public async Task TcpLoopback_MaxPayloadSizeFrame_TransfersIntact()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        byte[] maxPayload = new byte[ProtocolConstants.MaxPayloadSize];
        for (int i = 0; i < maxPayload.Length; i++)
        {
            maxPayload[i] = (byte)(i % 256);
        }

        Task writeTask = FrameCodec.WriteFrameAsync(client.GetStream(), maxPayload, cts.Token);
        Task<byte[]?> readTask = FrameCodec.ReadFrameAsync(server.GetStream(), cts.Token);

        await Task.WhenAll(writeTask, readTask);

        byte[]? received = await readTask;
        Assert.IsNotNull(received);
        Assert.HasCount(ProtocolConstants.MaxPayloadSize, received);
        CollectionAssert.AreEqual(maxPayload, received);
    }

    [TestMethod]
    public async Task TcpLoopback_ConsecutivePackets_MaintainsOrderAndBoundaries_TC046()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        const int packetCount = 10;
        NetworkStream clientStream = client.GetStream();
        NetworkStream serverStream = server.GetStream();

        Task sendAllTask = Task.Run(async () =>
        {
            for (int i = 0; i < packetCount; i++)
            {
                Packet packet = PacketSerializer.CreatePacket(
                    MessageType.ChatSend,
                    new ChatSendRequest
                    {
                        ReceiverId = SampleReceiverId,
                        Content = $"Packet #{i}"
                    },
                    Guid.NewGuid());

                await FrameCodec.WritePacketAsync(clientStream, packet, cts.Token);
            }
        }, cts.Token);

        for (int i = 0; i < packetCount; i++)
        {
            Packet? received = await FrameCodec.ReadPacketAsync(serverStream, cts.Token);
            Assert.IsNotNull(received);
            ChatSendRequest dto = PacketSerializer.DeserializePayload<ChatSendRequest>(received);
            Assert.AreEqual($"Packet #{i}", dto.Content);
        }

        await sendAllTask;
    }

    [TestMethod]
    public async Task TcpLoopback_RawFrameWithInvalidPayloadSchema_SupportsRequestIdExtraction_TC047()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        string brokenSchemaJson =
            "{\"version\":1,\"type\":\"CHAT_SEND\",\"requestId\":\""
            + SampleRequestId
            + "\",\"payload\":{\"unexpectedField\":true}}";
        byte[] rawPayload = Encoding.UTF8.GetBytes(brokenSchemaJson);

        await FrameCodec.WriteFrameAsync(client.GetStream(), rawPayload, cts.Token);
        byte[]? receivedRaw = await FrameCodec.ReadFrameAsync(server.GetStream(), cts.Token);

        Assert.IsNotNull(receivedRaw);
        Assert.ThrowsExactly<JsonException>(() => PacketSerializer.Deserialize(receivedRaw));

        bool extracted = PacketSerializer.TryExtractRequestId(receivedRaw, out Guid correlatedId);
        Assert.IsTrue(extracted);
        Assert.AreEqual(SampleRequestId, correlatedId);
    }

    [TestMethod]
    public async Task TcpLoopback_PeerFinMidFrame_ThrowsEndOfStreamException_TC050()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        byte[] partialFrame = [.. CreateRawHeader(32), 0x7B, 0x22, 0x61];
        await client.GetStream().WriteAsync(partialFrame, cts.Token);
        await client.GetStream().FlushAsync(cts.Token);
        client.Client.Shutdown(SocketShutdown.Send);

        await Assert.ThrowsExactlyAsync<EndOfStreamException>(() =>
            FrameCodec.ReadFrameAsync(server.GetStream(), TimeSpan.FromSeconds(2), cts.Token));
    }

    [TestMethod]
    public async Task TcpLoopback_PartialFrameStall_ThrowsTimeoutException()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        (TcpClient client, TcpClient server) = await CreateLoopbackPairAsync(cts.Token);
        using var _ = client;
        using var __ = server;

        byte[] incompleteHeader = [0x00, 0x00];
        await client.GetStream().WriteAsync(incompleteHeader, cts.Token);
        await client.GetStream().FlushAsync(cts.Token);

        await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
            FrameCodec.ReadFrameAsync(server.GetStream(), TimeSpan.FromMilliseconds(150), cts.Token));
    }

    private static async Task<(TcpClient Client, TcpClient Server)> CreateLoopbackPairAsync(
        CancellationToken cancellationToken)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var client = new TcpClient { NoDelay = true };

        try
        {
            Task connectTask = client.ConnectAsync(IPAddress.Loopback, port, cancellationToken).AsTask();
            Task<TcpClient> acceptTask = listener.AcceptTcpClientAsync(cancellationToken).AsTask();

            await Task.WhenAll(connectTask, acceptTask);

            TcpClient server = await acceptTask;
            server.NoDelay = true;
            return (client, server);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static byte[] CreateRawHeader(int length)
    {
        byte[] header = new byte[ProtocolConstants.HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header, length);
        return header;
    }

    private sealed class ChunkedReadStream : Stream
    {
        private readonly byte[] _data;
        private readonly int[] _chunkSizes;
        private int _position;
        private int _chunkIndex;

        public ChunkedReadStream(byte[] data, int[] chunkSizes)
        {
            _data = data;
            _chunkSizes = chunkSizes;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadCore(buffer.AsSpan(offset, count));
        }

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(ReadCore(buffer.Span));
        }

        public override Task<int> ReadAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(ReadCore(buffer.AsSpan(offset, count)));
        }

        private int ReadCore(Span<byte> destination)
        {
            int remaining = _data.Length - _position;
            if (remaining <= 0 || destination.Length == 0)
            {
                return 0;
            }

            int maxChunk = _chunkSizes[_chunkIndex % _chunkSizes.Length];
            _chunkIndex++;

            int toCopy = Math.Min(remaining, Math.Min(destination.Length, maxChunk));
            _data.AsSpan(_position, toCopy).CopyTo(destination);
            _position += toCopy;
            return toCopy;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class DelayedReadStream : Stream
    {
        private readonly byte[] _data;
        private readonly int[] _chunkSizes;
        private readonly TimeSpan _firstReadDelay;
        private readonly TimeSpan _subsequentReadDelay;
        private int _position;
        private int _chunkIndex;
        private int _readCount;

        public DelayedReadStream(
            byte[] data,
            int[] chunkSizes,
            TimeSpan firstReadDelay,
            TimeSpan subsequentReadDelay)
        {
            _data = data;
            _chunkSizes = chunkSizes;
            _firstReadDelay = firstReadDelay;
            _subsequentReadDelay = subsequentReadDelay;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => _data.Length;

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            TimeSpan delay = _readCount == 0 ? _firstReadDelay : _subsequentReadDelay;
            _readCount++;

            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }

            int remaining = _data.Length - _position;
            if (remaining <= 0 || buffer.Length == 0)
            {
                return 0;
            }

            int maxChunk = _chunkSizes[_chunkIndex % _chunkSizes.Length];
            _chunkIndex++;

            int toCopy = Math.Min(remaining, Math.Min(buffer.Length, maxChunk));
            _data.AsSpan(_position, toCopy).CopyTo(buffer.Span);
            _position += toCopy;
            return toCopy;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class MidFrameBlockingReadStream : Stream
    {
        private readonly byte _firstByte;
        private readonly TaskCompletionSource _secondReadEntered =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _returnedFirstByte;

        public MidFrameBlockingReadStream(byte firstByte)
        {
            _firstByte = firstByte;
        }

        public Task SecondReadEntered => _secondReadEntered.Task;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 0;
        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override void Flush()
        {
        }

        public override async ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_returnedFirstByte)
            {
                _returnedFirstByte = true;
                buffer.Span[0] = _firstByte;
                return 1;
            }

            _secondReadEntered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class BlockingWriteStream : Stream
    {
        private readonly TaskCompletionSource _writeEntered =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WriteEntered => _writeEntered.Task;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => 0;
        public override long Position { get => 0; set => throw new NotSupportedException(); }

        public override void Flush()
        {
        }

        public override async ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
        {
            _writeEntered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }

        public override Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            return WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}