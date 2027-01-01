using System.Net;
using System.Net.Sockets;
using Chat.Server.Handlers;
using Chat.Server.Sessions;
using Chat.Server.Storage;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Chat.Tests.Integration;

[TestClass]
public sealed class ChatHandlerTests
{
    private static readonly TimeSpan IoTimeout =
        TimeSpan.FromSeconds(2);

    private readonly List<TestPeer> _peers = new();
    private SessionManager _sessionManager = null!;
    private MessageStore _messageStore = null!;
    private ChatHandler _handler = null!;

    [TestInitialize]
    public void Setup()
    {
        _sessionManager = new SessionManager();
        _messageStore = new MessageStore();
        _handler = new ChatHandler(
            _sessionManager,
            _messageStore);
    }

    [TestCleanup]
    public void Cleanup()
    {
        foreach (TestPeer peer in _peers)
        {
            peer.Dispose();
        }

        _peers.Clear();
    }

    [TestMethod]
    public async Task ChatSend_WhenRecipientReady_SendsChatReceiveThenAckAndStoresMessage()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Người gửi",
                "111111",
                1);

        ReadySession recipient =
            await CreateReadySessionAsync(
                "Người nhận",
                "222222",
                2);

        const string content = "  Xin chào 😀  ";

        Guid requestId = await SendChatAsync(
            sender,
            recipient.UserId,
            content);

        Packet receivePacket =
            await ReadPacketAsync(
                recipient.Peer.ClientSide);

        Assert.AreEqual(
            MessageType.ChatReceive,
            receivePacket.Type);

        ChatReceivePayload receivePayload =
            PacketSerializer
                .DeserializePayload<ChatReceivePayload>(
                    receivePacket);

        Assert.AreEqual(
            content,
            receivePayload.Message.Content);

        Assert.AreEqual(
            sender.UserId,
            receivePayload.Message.SenderId);

        Assert.AreEqual(
            recipient.UserId,
            receivePayload.Message.ReceiverId);

        Assert.AreEqual(
            MessageKind.Text,
            receivePayload.Message.Kind);

        Packet ackPacket =
            await ReadPacketAsync(
                sender.Peer.ClientSide);

        Assert.AreEqual(
            MessageType.Ack,
            ackPacket.Type);

        Assert.AreEqual(
            requestId,
            ackPacket.RequestId);

        AckPayload ackPayload =
            PacketSerializer
                .DeserializePayload<AckPayload>(
                    ackPacket);

        Assert.AreEqual(
            receivePayload.Message.MessageId,
            ackPayload.Message.MessageId);

        Assert.AreEqual(
            receivePayload.Message.Sequence,
            ackPayload.Message.Sequence);

        Assert.AreEqual(1, _messageStore.Count);

        Assert.IsTrue(
            _messageStore.TryGet(
                ackPayload.Message.MessageId,
                out ChatMessage? stored));

        Assert.IsNotNull(stored);
        Assert.AreEqual(content, stored!.Content);

        // PinCount phải về 0 nên TryRemove thành công
        Assert.IsTrue(
            _messageStore.TryRemove(
                ackPayload.Message.MessageId));
    }

    [TestMethod]
    public async Task ChatSend_WhenRecipientOffline_ReturnsUserOffline()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        Guid requestId = await SendChatAsync(
            sender,
            Guid.NewGuid(),
            "hello");

        await ReadErrorAsync(
            sender.Peer.ClientSide,
            requestId,
            ErrorCodes.UserOffline);

        Assert.AreEqual(0, _messageStore.Count);
    }

    [TestMethod]
    public async Task ChatSend_WhenReceiverIsSelf_ReturnsInvalidReceiver()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        Guid requestId = await SendChatAsync(
            sender,
            sender.UserId,
            "hello");

        await ReadErrorAsync(
            sender.Peer.ClientSide,
            requestId,
            ErrorCodes.InvalidReceiver);

        Assert.AreEqual(0, _messageStore.Count);
    }

    [TestMethod]
    public async Task ChatSend_WhenReceiverIsEmptyGuid_ReturnsInvalidReceiver()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        Guid requestId = await SendChatAsync(
            sender,
            Guid.Empty,
            "hello");

        await ReadErrorAsync(
            sender.Peer.ClientSide,
            requestId,
            ErrorCodes.InvalidReceiver);

        Assert.AreEqual(0, _messageStore.Count);
    }

    [TestMethod]
    public async Task ChatSend_WhenContentIsWhitespace_ReturnsEmptyMessage()
    {
        await AssertContentErrorAsync(
            "   \t\r\n ",
            ErrorCodes.EmptyMessage);
    }

    [TestMethod]
    public async Task ChatSend_WhenContentTooLong_ReturnsMessageTooLong()
    {
        string content = new string(
            'a',
            ProtocolConstants.MaxMessageLength + 1);

        await AssertContentErrorAsync(
            content,
            ErrorCodes.MessageTooLong);
    }

    [TestMethod]
    public async Task ChatSend_WhenContentHasInvalidCharacter_ReturnsInvalidContent()
    {
        await AssertContentErrorAsync(
            "hello\u0001world",
            ErrorCodes.InvalidContent);
    }

    [TestMethod]
    public async Task SendAndRouteAsync_WhenRecipientWriteFails_ReturnsDeliveryUncertainClosesRecipientAndReleasesLease()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        ReadySession recipient =
            await CreateReadySessionAsync(
                "Recipient",
                "222222",
                2);

        ChatMessage message = _handler.CreateMessage(
            sender.Session,
            recipient.UserId,
            "hello");

        // Làm stream của recipient lỗi
        // nhưng session vẫn ở trạng thái Ready
        recipient.Session.NetworkStream.Dispose();

        Guid requestId = Guid.NewGuid();

        MessageDeliveryResult result =
            await _handler.SendAndRouteAsync(
                sender.Session,
                requestId,
                message,
                CancellationToken.None);

        Assert.AreEqual(
            MessageDeliveryResult.DeliveryUncertain,
            result);

        await ReadErrorAsync(
            sender.Peer.ClientSide,
            requestId,
            ErrorCodes.DeliveryUncertain);

        Assert.IsTrue(recipient.Session.IsClosed);

        Assert.AreEqual(1, _messageStore.Count);

        Assert.IsTrue(
            _messageStore.TryGet(
                message.MessageId,
                out _));

        // PinCount phải về 0 nên TryRemove thành công
        Assert.IsTrue(
            _messageStore.TryRemove(
                message.MessageId));
    }

    [TestMethod]
    public async Task SendAndRouteAsync_WhenMessageStoreFullAndPinned_ReturnsServerBusy()
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        ReadySession recipient =
            await CreateReadySessionAsync(
                "Recipient",
                "222222",
                2);

        // Kho chỉ chứa 1 tin
        var smallStore = new MessageStore(capacity: 1);
        var handler = new ChatHandler(
            _sessionManager,
            smallStore);

        // Tin đầu tiên được giữ lease
        ChatMessage heldMessage = handler.CreateMessage(
            sender.Session,
            recipient.UserId,
            "held");

        Assert.IsTrue(smallStore.TryAdd(heldMessage));

        Assert.IsTrue(
            smallStore.TryAcquire(
                heldMessage.MessageId,
                out MessageStore.MessageLease? lease));

        Assert.IsNotNull(lease);

        try
        {
            ChatMessage newMessage = handler.CreateMessage(
                sender.Session,
                recipient.UserId,
                "new");

            Guid requestId = Guid.NewGuid();

            MessageDeliveryResult result =
                await handler.SendAndRouteAsync(
                    sender.Session,
                    requestId,
                    newMessage,
                    CancellationToken.None);

            Assert.AreEqual(
                MessageDeliveryResult.ServerBusy,
                result);

            await ReadErrorAsync(
                sender.Peer.ClientSide,
                requestId,
                ErrorCodes.ServerBusy);
        }
        finally
        {
            lease!.Dispose();
        }
    }

    private async Task AssertContentErrorAsync(
        string content,
        string expectedCode)
    {
        ReadySession sender =
            await CreateReadySessionAsync(
                "Sender",
                "111111",
                1);

        Guid requestId = await SendChatAsync(
            sender,
            Guid.NewGuid(),
            content);

        await ReadErrorAsync(
            sender.Peer.ClientSide,
            requestId,
            expectedCode);

        Assert.AreEqual(0, _messageStore.Count);
    }

    private async Task<Guid> SendChatAsync(
        ReadySession sender,
        Guid receiverId,
        string content)
    {
        Guid requestId = Guid.NewGuid();

        Packet request =
            PacketSerializer.CreatePacket(
                MessageType.ChatSend,
                new ChatSendRequest
                {
                    ReceiverId = receiverId,
                    Content = content
                },
                requestId);

        await _handler.HandleAsync(
            sender.Session,
            request,
            CancellationToken.None);

        return requestId;
    }

    private static async Task<Packet> ReadPacketAsync(
        TcpClient client)
    {
        using var cts =
            new CancellationTokenSource(IoTimeout);

        Packet? packet =
            await FrameCodec.ReadPacketAsync(
                client.GetStream(),
                IoTimeout,
                cts.Token);

        Assert.IsNotNull(packet);
        return packet!;
    }

    private static async Task ReadErrorAsync(
        TcpClient client,
        Guid expectedRequestId,
        string expectedCode)
    {
        Packet packet = await ReadPacketAsync(client);

        Assert.AreEqual(
            MessageType.Error,
            packet.Type);

        Assert.AreEqual(
            expectedRequestId,
            packet.RequestId);

        ErrorPayload payload =
            PacketSerializer
                .DeserializePayload<ErrorPayload>(
                    packet);

        Assert.AreEqual(
            expectedCode,
            payload.Code);
    }

    private async Task<ReadySession>
        CreateReadySessionAsync(
            string displayName,
            string uid,
            int avatarId)
    {
        TestPeer peer = await CreatePeerAsync();

        Guid userId = Guid.NewGuid();

        var userInfo = new UserInfo
        {
            UserId = userId,
            DisplayName = displayName,
            AvatarId = avatarId,
            Uid = uid
        };

        var session = new ClientSession(
            Guid.NewGuid(),
            peer.ServerSide);

        Assert.IsTrue(
            _sessionManager.Register(session));

        Assert.IsTrue(
            session.TryMarkAuthenticated(userId));

        Assert.IsTrue(
            session.TrySetUserInfo(userInfo));

        Assert.IsTrue(
            session.TryMarkReady());

        return new ReadySession(
            peer,
            session,
            userId);
    }

    private async Task<TestPeer> CreatePeerAsync()
    {
        var listener = new TcpListener(
            IPAddress.Loopback,
            0);

        listener.Start();

        try
        {
            int port =
                ((IPEndPoint)listener.LocalEndpoint).Port;

            var clientSide = new TcpClient();

            Task<TcpClient> acceptTask =
                listener.AcceptTcpClientAsync();

            await clientSide.ConnectAsync(
                IPAddress.Loopback,
                port);

            TcpClient serverSide =
                await acceptTask;

            var peer = new TestPeer(
                clientSide,
                serverSide);

            _peers.Add(peer);

            return peer;
        }
        finally
        {
            listener.Stop();
        }
    }

    private sealed record ReadySession(
        TestPeer Peer,
        ClientSession Session,
        Guid UserId);

    private sealed class TestPeer : IDisposable
    {
        public TestPeer(
            TcpClient clientSide,
            TcpClient serverSide)
        {
            ClientSide = clientSide;
            ServerSide = serverSide;
        }

        public TcpClient ClientSide { get; }

        public TcpClient ServerSide { get; }

        public void Dispose()
        {
            try
            {
                ClientSide.Dispose();
            }
            catch
            {
                // Bỏ qua
            }

            try
            {
                ServerSide.Dispose();
            }
            catch
            {
                // Bỏ qua
            }
        }
    }
}