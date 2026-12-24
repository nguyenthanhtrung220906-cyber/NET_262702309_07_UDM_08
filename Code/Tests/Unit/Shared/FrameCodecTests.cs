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
}