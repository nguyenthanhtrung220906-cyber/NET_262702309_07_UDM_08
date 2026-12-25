using System.Text;
using System.Text.Json;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Tests.Unit.Shared;

[TestClass]
public sealed class SerializationTests
{
    private static readonly Guid UserIdA =
        Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid UserIdB =
        Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly Guid MessageId =
        Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static readonly Guid OriginalMessageId =
        Guid.Parse("44444444-4444-4444-8444-444444444444");

    private static readonly Guid RequestId =
        Guid.Parse("55555555-5555-4555-8555-555555555555");

    private static readonly DateTimeOffset FixedUtcTimestamp =
        new(2026, 12, 24, 10, 30, 0, TimeSpan.Zero);

    private static UserInfo CreateUser(
        Guid userId,
        string displayName = "Nguyen Thanh Trung",
        int avatarId = 3,
        string uid = "000001")
    {
        return new UserInfo
        {
            UserId = userId,
            DisplayName = displayName,
            AvatarId = avatarId,
            Uid = uid
        };
    }

    private static ChatMessage CreateMessage(
        MessageKind kind,
        string content = "Standard test message",
        DateTimeOffset? sentAt = null,
        ReplyInfo? replyInfo = null)
    {
        return new ChatMessage
        {
            MessageId = MessageId,
            Sequence = 42L,
            SenderId = UserIdA,
            SenderName = "User A",
            SenderAvatarId = 2,
            SenderUid = "000001",
            ReceiverId = UserIdB,
            Content = content,
            SentAt = sentAt ?? FixedUtcTimestamp,
            Kind = kind,
            ReplyInfo = replyInfo
        };
    }

    private static Packet RoundTrip(Packet source)
    {
        byte[] bytes = PacketSerializer.Serialize(source);
        return PacketSerializer.Deserialize(bytes);
    }

    [TestMethod]
    public void RoundTrip_LoginRequest_PreservesCredentialsAndEnvelope()
    {
        var packet = PacketSerializer.CreatePacket(
            MessageType.LoginRequest,
            new LoginRequest
            {
                Username = "member01",
                Password = "DemoPassword@2026"
            },
            RequestId);

        Packet decoded = RoundTrip(packet);
        LoginRequest dto = PacketSerializer.DeserializePayload<LoginRequest>(decoded);

        Assert.AreEqual(ProtocolConstants.Version, decoded.Version);
        Assert.AreEqual(MessageType.LoginRequest, decoded.Type);
        Assert.AreEqual(RequestId, decoded.RequestId);
        Assert.AreEqual("member01", dto.Username);
        Assert.AreEqual("DemoPassword@2026", dto.Password);
    }

    [TestMethod]
    public void RoundTrip_LoginOk_PreservesUserAndProfileFlag()
    {
        var packet = PacketSerializer.CreatePacket(
            MessageType.LoginOk,
            new LoginOkResponse
            {
                User = CreateUser(UserIdA, displayName: "Nguyễn Thành Trung", avatarId: 3, uid: "000007"),
                ProfileRequired = true
            },
            RequestId);

        Packet decoded = RoundTrip(packet);
        LoginOkResponse dto = PacketSerializer.DeserializePayload<LoginOkResponse>(decoded);

        Assert.AreEqual(MessageType.LoginOk, decoded.Type);
        Assert.AreEqual(RequestId, decoded.RequestId);
        Assert.IsTrue(dto.ProfileRequired);
        Assert.AreEqual(UserIdA, dto.User.UserId);
        Assert.AreEqual("000007", dto.User.Uid);
        Assert.AreEqual("Nguyễn Thành Trung", dto.User.DisplayName);
        Assert.AreEqual(3, dto.User.AvatarId);
    }

    [TestMethod]
    public void RoundTrip_ProfileSetupAndProfileOk_PreservesDisplayNameAndAvatarId()
    {
        var setupPacket = PacketSerializer.CreatePacket(
            MessageType.ProfileSetupRequest,
            new ProfileSetupRequest
            {
                DisplayName = "Nguyễn Hòa Trọng",
                AvatarId = 5
            },
            RequestId);

        ProfileSetupRequest setupDto = PacketSerializer.DeserializePayload<ProfileSetupRequest>(
            RoundTrip(setupPacket));

        Assert.AreEqual("Nguyễn Hòa Trọng", setupDto.DisplayName);
        Assert.AreEqual(5, setupDto.AvatarId);

        var okPacket = PacketSerializer.CreatePacket(
            MessageType.ProfileOk,
            new ProfileOkResponse
            {
                User = CreateUser(UserIdA, displayName: "Nguyễn Hòa Trọng", avatarId: 5, uid: "000001")
            },
            RequestId);

        ProfileOkResponse okDto = PacketSerializer.DeserializePayload<ProfileOkResponse>(
            RoundTrip(okPacket));

        Assert.AreEqual("000001", okDto.User.Uid);
        Assert.AreEqual("Nguyễn Hòa Trọng", okDto.User.DisplayName);
        Assert.AreEqual(5, okDto.User.AvatarId);
    }

    [TestMethod]
    public void RoundTrip_SearchUserRequestAndResult_PreservesLeadingZeroUidAndOnlineStatus()
    {
        var requestPacket = PacketSerializer.CreatePacket(
            MessageType.SearchUserRequest,
            new SearchUserRequest { Uid = "000099" },
            RequestId);

        SearchUserRequest requestDto = PacketSerializer.DeserializePayload<SearchUserRequest>(
            RoundTrip(requestPacket));

        Assert.AreEqual("000099", requestDto.Uid);

        var resultPacket = PacketSerializer.CreatePacket(
            MessageType.SearchUserResult,
            new UserSearchResult
            {
                User = CreateUser(UserIdB, displayName: "User B", avatarId: 0, uid: "000099"),
                IsOnline = false
            },
            RequestId);

        UserSearchResult resultDto = PacketSerializer.DeserializePayload<UserSearchResult>(
            RoundTrip(resultPacket));

        Assert.IsFalse(resultDto.IsOnline);
        Assert.AreEqual(UserIdB, resultDto.User.UserId);
        Assert.AreEqual("000099", resultDto.User.Uid);
    }

    [TestMethod]
    public void RoundTrip_UserList_PreservesInt64RevisionAndUsers()
    {
        long revision = (long)int.MaxValue + 123L;
        var packet = PacketSerializer.CreatePacket(
            MessageType.UserList,
            new UserListPayload
            {
                Revision = revision,
                Users =
                [
                    CreateUser(UserIdA, displayName: "User A", avatarId: 1, uid: "000001"),
                    CreateUser(UserIdB, displayName: "User A", avatarId: 7, uid: "000002")
                ]
            });

        Packet decoded = RoundTrip(packet);
        UserListPayload dto = PacketSerializer.DeserializePayload<UserListPayload>(decoded);

        Assert.IsNull(decoded.RequestId);
        Assert.AreEqual(revision, dto.Revision);
        Assert.HasCount(2, dto.Users);
        Assert.AreEqual("000001", dto.Users[0].Uid);
        Assert.AreEqual("000002", dto.Users[1].Uid);
    }

    [TestMethod]
    public void RoundTrip_ChatReplyForwardRequests_PreservesAllFields()
    {
        var chatSend = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = UserIdB,
                Content = "Private message payload"
            },
            RequestId);

        ChatSendRequest chatDto = PacketSerializer.DeserializePayload<ChatSendRequest>(
            RoundTrip(chatSend));

        Assert.AreEqual(UserIdB, chatDto.ReceiverId);
        Assert.AreEqual("Private message payload", chatDto.Content);

        var replySend = PacketSerializer.CreatePacket(
            MessageType.ReplySend,
            new ReplySendRequest
            {
                ReceiverId = UserIdB,
                ReplyToMessageId = OriginalMessageId,
                Content = "Reply content"
            },
            RequestId);

        ReplySendRequest replyDto = PacketSerializer.DeserializePayload<ReplySendRequest>(
            RoundTrip(replySend));

        Assert.AreEqual(UserIdB, replyDto.ReceiverId);
        Assert.AreEqual(OriginalMessageId, replyDto.ReplyToMessageId);
        Assert.AreEqual("Reply content", replyDto.Content);

        var forwardSend = PacketSerializer.CreatePacket(
            MessageType.ForwardSend,
            new ForwardSendRequest
            {
                ReceiverId = UserIdB,
                SourceMessageId = OriginalMessageId
            },
            RequestId);

        ForwardSendRequest forwardDto = PacketSerializer.DeserializePayload<ForwardSendRequest>(
            RoundTrip(forwardSend));

        Assert.AreEqual(UserIdB, forwardDto.ReceiverId);
        Assert.AreEqual(OriginalMessageId, forwardDto.SourceMessageId);
    }

    [TestMethod]
    public void RoundTrip_ChatReceiveAckErrorDisconnectShutdown_PreservesAllFields()
    {
        var replyMessage = CreateMessage(
            MessageKind.Reply,
            content: "Reply body",
            replyInfo: new ReplyInfo
            {
                OriginalMessageId = OriginalMessageId,
                OriginalSenderName = "User A",
                OriginalContent = "Original body"
            });

        var chatReceive = PacketSerializer.CreatePacket(
            MessageType.ChatReceive,
            new ChatReceivePayload { Message = replyMessage });

        ChatReceivePayload receiveDto = PacketSerializer.DeserializePayload<ChatReceivePayload>(
            RoundTrip(chatReceive));

        Assert.AreEqual(MessageKind.Reply, receiveDto.Message.Kind);
        Assert.IsNotNull(receiveDto.Message.ReplyInfo);
        Assert.AreEqual(OriginalMessageId, receiveDto.Message.ReplyInfo.OriginalMessageId);
        Assert.AreEqual("User A", receiveDto.Message.ReplyInfo.OriginalSenderName);
        Assert.AreEqual("Original body", receiveDto.Message.ReplyInfo.OriginalContent);

        var ackPacket = PacketSerializer.CreatePacket(
            MessageType.Ack,
            new AckPayload { Message = CreateMessage(MessageKind.Forward, content: "Forwarded body") },
            RequestId);

        Packet decodedAck = RoundTrip(ackPacket);
        AckPayload ackDto = PacketSerializer.DeserializePayload<AckPayload>(decodedAck);

        Assert.AreEqual(RequestId, decodedAck.RequestId);
        Assert.AreEqual(MessageKind.Forward, ackDto.Message.Kind);
        Assert.IsNull(ackDto.Message.ReplyInfo);

        var errorPacket = PacketSerializer.CreatePacket(
            MessageType.Error,
            new ErrorPayload
            {
                Code = ErrorCodes.UserOffline,
                Message = "Recipient is offline."
            });

        Packet decodedError = RoundTrip(errorPacket);
        ErrorPayload errorDto = PacketSerializer.DeserializePayload<ErrorPayload>(decodedError);

        Assert.IsNull(decodedError.RequestId);
        Assert.AreEqual(ErrorCodes.UserOffline, errorDto.Code);
        Assert.AreEqual("Recipient is offline.", errorDto.Message);

        var disconnectPacket = PacketSerializer.CreatePacket(
            MessageType.Disconnect,
            new DisconnectPayload());

        Packet decodedDisconnect = RoundTrip(disconnectPacket);
        DisconnectPayload disconnectDto = PacketSerializer.DeserializePayload<DisconnectPayload>(decodedDisconnect);

        Assert.IsNotNull(disconnectDto);
        Assert.AreEqual(JsonValueKind.Object, decodedDisconnect.Payload.ValueKind);

        var shutdownPacket = PacketSerializer.CreatePacket(
            MessageType.ServerShutdown,
            new ServerShutdownPayload { Reason = "Server maintenance." });

        ServerShutdownPayload shutdownDto = PacketSerializer.DeserializePayload<ServerShutdownPayload>(
            RoundTrip(shutdownPacket));

        Assert.AreEqual("Server maintenance.", shutdownDto.Reason);
    }

    [TestMethod]
    [DataRow("Tiếng Việt có dấu: ă â đ ê ô ơ ư - ĐẶC TẢ UDM_08")]
    [DataRow("Line 1\r\nLine 2\n\tIndented line 3")]
    [DataRow("\U0001F44B\U0001F600\U0001F389")]
    [DataRow("Xin chào \U0001F44B hẹn gặp lúc 19:00 \U0001F44D")]
    public void RoundTrip_UnicodeVietnameseMultilineAndEmoji_PreservesExactContent(string content)
    {
        var packet = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = UserIdB,
                Content = content
            },
            RequestId);

        ChatSendRequest decoded = PacketSerializer.DeserializePayload<ChatSendRequest>(
            RoundTrip(packet));

        Assert.AreEqual(content, decoded.Content);
    }

    [TestMethod]
    public void Serialize_WireFormat_UsesCamelCaseStringEnumUtcAndOmitsNulls()
    {
        var vietnamTime = new DateTimeOffset(2026, 12, 24, 17, 30, 0, TimeSpan.FromHours(7));
        var message = CreateMessage(MessageKind.Text, content: "Wire format check", sentAt: vietnamTime);

        var packet = PacketSerializer.CreatePacket(
            MessageType.ChatReceive,
            new ChatReceivePayload { Message = message });

        byte[] utf8 = PacketSerializer.Serialize(packet);
        using JsonDocument doc = JsonDocument.Parse(utf8);
        JsonElement root = doc.RootElement;

        Assert.IsTrue(root.TryGetProperty("version", out _));
        Assert.IsTrue(root.TryGetProperty("type", out _));
        Assert.IsTrue(root.TryGetProperty("payload", out JsonElement payload));
        Assert.IsFalse(root.TryGetProperty("requestId", out _));
        Assert.IsFalse(root.TryGetProperty("Version", out _));

        JsonElement messageNode = payload.GetProperty("message");
        Assert.AreEqual("Text", messageNode.GetProperty("kind").GetString());
        Assert.IsFalse(messageNode.TryGetProperty("replyInfo", out _));

        string? serializedSentAt = messageNode.GetProperty("sentAt").GetString();
        Assert.IsNotNull(serializedSentAt);
        Assert.IsTrue(
            serializedSentAt.EndsWith("Z", StringComparison.Ordinal)
            || serializedSentAt.EndsWith("+00:00", StringComparison.Ordinal));

        ChatReceivePayload decoded = PacketSerializer.DeserializePayload<ChatReceivePayload>(
            PacketSerializer.Deserialize(utf8));

        Assert.AreEqual(TimeSpan.Zero, decoded.Message.SentAt.Offset);
        Assert.AreEqual(vietnamTime.ToUniversalTime(), decoded.Message.SentAt);
    }

    [TestMethod]
    public void Deserialize_WhitespaceContent_PassesSchemaValidationForServerBusinessRules()
    {
        var packet = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = UserIdB,
                Content = "   "
            },
            RequestId);

        ChatSendRequest decoded = PacketSerializer.DeserializePayload<ChatSendRequest>(
            RoundTrip(packet));

        Assert.AreEqual("   ", decoded.Content);
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("\"text\"")]
    [DataRow("\"REPLY\"")]
    [DataRow("\"Unknown\"")]
    public void Deserialize_InvalidMessageKind_ThrowsJsonException(string invalidKindJson)
    {
        string json = BuildChatReceiveJson(kindJson: invalidKindJson, sentAt: "2026-12-24T10:00:00Z");

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));
    }

    [TestMethod]
    [DataRow("2026-12-24T17:00:00+07:00")]
    [DataRow("2026-12-24T10:00:00")]
    [DataRow("not-a-timestamp")]
    public void Deserialize_NonUtcOrInvalidTimestamp_ThrowsJsonException(string invalidTimestamp)
    {
        string json = BuildChatReceiveJson(kindJson: "\"Text\"", sentAt: invalidTimestamp);

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));
    }

    [TestMethod]
    public void CreatePacket_ReplyWithoutReplyInfo_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.CreatePacket(
                MessageType.ChatReceive,
                new ChatReceivePayload
                {
                    Message = CreateMessage(MessageKind.Reply, replyInfo: null)
                }));
    }

    [TestMethod]
    [DataRow(MessageKind.Text)]
    [DataRow(MessageKind.Forward)]
    public void CreatePacket_NonReplyWithReplyInfo_ThrowsJsonException(MessageKind kind)
    {
        var snapshot = new ReplyInfo
        {
            OriginalMessageId = OriginalMessageId,
            OriginalSenderName = "User A",
            OriginalContent = "Original"
        };

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.CreatePacket(
                MessageType.ChatReceive,
                new ChatReceivePayload
                {
                    Message = CreateMessage(kind, replyInfo: snapshot)
                }));
    }

    [TestMethod]
    public void SerializeAndDeserialize_EmptyOrOversizedPayload_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(ReadOnlySpan<byte>.Empty));

        byte[] oversizedRaw = new byte[ProtocolConstants.MaxPayloadSize + 1];
        Array.Fill(oversizedRaw, (byte)' ');

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(oversizedRaw));

        var oversizedPacket = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = UserIdB,
                Content = new string('A', ProtocolConstants.MaxPayloadSize)
            },
            RequestId);

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Serialize(oversizedPacket));
    }

    [TestMethod]
    public void Deserialize_InvalidUtf8ByteSequences_ThrowsJsonException()
    {
        byte[] invalidRawBytes = [0xFF, 0xFE, 0xFD, 0xFC];
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(invalidRawBytes));

        byte[] prefix = Encoding.UTF8.GetBytes(
            "{\"version\":1,\"type\":\"CHAT_SEND\",\"requestId\":\""
            + RequestId
            + "\",\"payload\":{\"receiverId\":\""
            + UserIdB
            + "\",\"content\":\"abc");
        byte[] truncatedUtf8 = [0xC3, 0x28];
        byte[] suffix = Encoding.UTF8.GetBytes("def\"}}");

        byte[] malformedPacket = [.. prefix, .. truncatedUtf8, .. suffix];
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(malformedPacket));
    }

    private static string BuildChatReceiveJson(string kindJson, string sentAt)
    {
        return "{"
            + "\"version\":1,"
            + "\"type\":\"CHAT_RECEIVE\","
            + "\"payload\":{"
            + "\"message\":{"
            + "\"messageId\":\"" + MessageId + "\","
            + "\"sequence\":1,"
            + "\"senderId\":\"" + UserIdA + "\","
            + "\"senderName\":\"User A\","
            + "\"senderAvatarId\":0,"
            + "\"senderUid\":\"000001\","
            + "\"receiverId\":\"" + UserIdB + "\","
            + "\"content\":\"Hi\","
            + "\"sentAt\":\"" + sentAt + "\","
            + "\"kind\":" + kindJson
            + "}}}";
    }
}