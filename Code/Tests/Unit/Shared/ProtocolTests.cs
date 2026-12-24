using System.Reflection;
using System.Text;
using System.Text.Json;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Tests.Unit.Shared;

[TestClass]
public sealed class ProtocolTests
{
    private const string SampleRequestIdText = "11111111-1111-4111-8111-111111111111";
    private const string SampleUserIdText = "22222222-2222-4222-8222-222222222222";

    private static readonly Guid SampleRequestId = Guid.Parse(SampleRequestIdText);
    private static readonly Guid SampleUserId = Guid.Parse(SampleUserIdText);

    [TestMethod]
    public void ProtocolConstants_AllPublicFields_MatchV01Specification()
    {
        var expected = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [nameof(ProtocolConstants.Version)] = 1,
            [nameof(ProtocolConstants.HeaderSize)] = 4,
            [nameof(ProtocolConstants.MinPayloadSize)] = 1,
            [nameof(ProtocolConstants.MaxPayloadSize)] = 65_536,
            [nameof(ProtocolConstants.MinDisplayNameLength)] = 1,
            [nameof(ProtocolConstants.MaxDisplayNameLength)] = 30,
            [nameof(ProtocolConstants.MaxMessageLength)] = 2_000,
            [nameof(ProtocolConstants.UidLength)] = 6,
            [nameof(ProtocolConstants.MinUsernameLength)] = 3,
            [nameof(ProtocolConstants.MaxUsernameLength)] = 30,
            [nameof(ProtocolConstants.MinPasswordLength)] = 8,
            [nameof(ProtocolConstants.MaxPasswordLength)] = 64,
            [nameof(ProtocolConstants.AvatarCount)] = 8,
            [nameof(ProtocolConstants.MinAvatarId)] = 0,
            [nameof(ProtocolConstants.MaxAvatarId)] = 7,
            [nameof(ProtocolConstants.DefaultAvatarId)] = 0,
            [nameof(ProtocolConstants.MaxConnections)] = 32,
            [nameof(ProtocolConstants.ServerMessageCapacity)] = 5_000,
            [nameof(ProtocolConstants.ClientMessageCapacity)] = 5_000,
            [nameof(ProtocolConstants.ServerLogCapacity)] = 200,
            [nameof(ProtocolConstants.ConnectTimeout)] = TimeSpan.FromSeconds(5),
            [nameof(ProtocolConstants.LoginTimeout)] = TimeSpan.FromSeconds(5),
            [nameof(ProtocolConstants.FrameCompletionTimeout)] = TimeSpan.FromSeconds(10),
            [nameof(ProtocolConstants.SendLockTimeout)] = TimeSpan.FromSeconds(5),
            [nameof(ProtocolConstants.WriteTimeout)] = TimeSpan.FromSeconds(5),
            [nameof(ProtocolConstants.RequestResponseTimeout)] = TimeSpan.FromSeconds(10),
            [nameof(ProtocolConstants.ProfileSetupTimeout)] = TimeSpan.FromMinutes(5),
            [nameof(ProtocolConstants.MaxLoginAttempts)] = 5,
            [nameof(ProtocolConstants.LoginRateLimitWindow)] = TimeSpan.FromSeconds(60)
        };

        FieldInfo[] actualFields = typeof(ProtocolConstants)
            .GetFields(BindingFlags.Public | BindingFlags.Static);

        Assert.HasCount(expected.Count, actualFields);

        foreach (FieldInfo field in actualFields)
        {
            Assert.IsTrue(
                expected.TryGetValue(field.Name, out object? expectedValue),
                $"Unexpected field in ProtocolConstants: {field.Name}");
            Assert.AreEqual(
                expectedValue,
                field.GetValue(null),
                $"Value mismatch for ProtocolConstants.{field.Name}");
        }
    }

    [TestMethod]
    public void MessageType_PublicConstants_MatchExact15WireNames()
    {
        string[] expected =
        [
            "LOGIN_REQUEST",
            "LOGIN_OK",
            "PROFILE_SETUP_REQUEST",
            "PROFILE_OK",
            "USER_LIST",
            "SEARCH_USER_REQUEST",
            "SEARCH_USER_RESULT",
            "CHAT_SEND",
            "REPLY_SEND",
            "FORWARD_SEND",
            "CHAT_RECEIVE",
            "ACK",
            "ERROR",
            "DISCONNECT",
            "SERVER_SHUTDOWN"
        ];

        string[] actual = GetStringConstants(typeof(MessageType));

        Assert.HasCount(expected.Length, actual);
        CollectionAssert.AreEquivalent(expected, actual);
    }

    [TestMethod]
    public void ErrorCodes_PublicConstants_MatchExact27WireNames()
    {
        string[] expected =
        [
            "INVALID_REQUEST",
            "UNSUPPORTED_VERSION",
            "UNSUPPORTED_TYPE",
            "NOT_AUTHENTICATED",
            "ALREADY_AUTHENTICATED",
            "INVALID_CREDENTIALS",
            "ACCOUNT_IN_USE",
            "LOGIN_RATE_LIMIT",
            "INVALID_NAME",
            "INVALID_AVATAR",
            "PROFILE_REQUIRED",
            "PROFILE_ALREADY_COMPLETED",
            "USER_NOT_FOUND",
            "INVALID_RECEIVER",
            "INVALID_UID",
            "USER_OFFLINE",
            "EMPTY_MESSAGE",
            "MESSAGE_TOO_LONG",
            "INVALID_CONTENT",
            "MESSAGE_NOT_FOUND",
            "ACCESS_DENIED",
            "INVALID_CONVERSATION",
            "SERVER_FULL",
            "SERVER_BUSY",
            "DELIVERY_UNCERTAIN",
            "INTERNAL_ERROR",
            "STORAGE_ERROR"
        ];

        string[] actual = GetStringConstants(typeof(ErrorCodes));

        Assert.HasCount(expected.Length, actual);
        CollectionAssert.AreEquivalent(expected, actual);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(2)]
    [DataRow(99)]
    public void Deserialize_UnsupportedVersion_ThrowsNotSupported_TC059(int badVersion)
    {
        string json = "{\"version\":" + badVersion + ",\"type\":\"DISCONNECT\",\"payload\":{}}";

        NotSupportedException ex = Assert.ThrowsExactly<NotSupportedException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));

        Assert.AreEqual(ErrorCodes.UnsupportedVersion, ex.Message);
    }

    [TestMethod]
    [DataRow("UNKNOWN_EVENT")]
    [DataRow("chat_send")]
    [DataRow("REGISTER_REQUEST")]
    public void Deserialize_UnsupportedType_ThrowsNotSupported_TC060(string badType)
    {
        string json = "{\"version\":1,\"type\":\"" + badType + "\",\"payload\":{}}";

        NotSupportedException ex = Assert.ThrowsExactly<NotSupportedException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));

        Assert.AreEqual(ErrorCodes.UnsupportedType, ex.Message);
    }

    [TestMethod]
    [DataRow("PING")]
    [DataRow("PONG")]
    [DataRow("DELIVERY_ACK")]
    [DataRow("GET_AVATAR")]
    [DataRow("UPLOAD_AVATAR")]
    public void Deserialize_RemovedV01PacketTypes_ThrowsUnsupportedType_TC107(string removedType)
    {
        string json = "{\"version\":1,\"type\":\"" + removedType + "\",\"payload\":{}}";

        NotSupportedException ex = Assert.ThrowsExactly<NotSupportedException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));

        Assert.AreEqual(ErrorCodes.UnsupportedType, ex.Message);
    }

    [TestMethod]
    [DataRow("{ not valid json")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("""{"type":"DISCONNECT","payload":{}}""")]
    [DataRow("""{"version":1,"payload":{}}""")]
    [DataRow("""{"version":1,"type":"DISCONNECT"}""")]
    [DataRow("""{"version":1,"type":"DISCONNECT","payload":null}""")]
    [DataRow("""{"version":1,"type":"DISCONNECT","payload":[]}""")]
    [DataRow("""{"version":1,"type":"DISCONNECT","payload":"text"}""")]
    [DataRow("""{"version":1,"type":"DISCONNECT","extra":123,"payload":{}}""")]
    [DataRow("""{"Version":1,"Type":"DISCONNECT","Payload":{}}""")]
    [DataRow("""{"version":1,"version":1,"type":"DISCONNECT","payload":{}}""")]
    [DataRow("""{"version":1,"type":"USER_LIST","payload":{"revision":1,"users":[null]}}""")]
    public void Deserialize_MalformedOrInvalidEnvelope_ThrowsJsonException_TC047(string invalidJson)
    {
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(invalidJson)));
    }

    [TestMethod]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"{REQ}","payload":{"receiverId":"{UID}","content":"hi","senderId":"{UID}"}}""")]
    [DataRow("""{"version":1,"type":"PROFILE_SETUP_REQUEST","requestId":"{REQ}","payload":{"displayName":"User","avatarId":1,"avatarBase64":"AAAA"}}""")]
    [DataRow("""{"version":1,"type":"SEARCH_USER_REQUEST","requestId":"{REQ}","payload":{"uid":"000001","uid":"000002"}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"{REQ}","payload":{"receiverId":"{UID}"}}""")]
    [DataRow("""{"version":1,"type":"SEARCH_USER_REQUEST","requestId":"{REQ}","payload":{"uid":1}}""")]
    public void Deserialize_InvalidPayloadSchemaOrSpoofedFields_ThrowsJsonException_TC047(string template)
    {
        string json = ExpandTokens(template);

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));
    }

    [TestMethod]
    public void CreateAndDeserialize_MissingOrEmptyRequestId_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.CreatePacket(
                MessageType.ChatSend,
                new ChatSendRequest { ReceiverId = SampleUserId, Content = "Hi" },
                requestId: null));

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.CreatePacket(
                MessageType.Disconnect,
                new DisconnectPayload(),
                requestId: Guid.Empty));

        const string emptyGuidJson =
            """{"version":1,"type":"ERROR","requestId":"00000000-0000-0000-0000-000000000000","payload":{"code":"INTERNAL_ERROR","message":"err"}}""";

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.Deserialize(Encoding.UTF8.GetBytes(emptyGuidJson)));
    }

    [TestMethod]
    public void CreatePacketAndDeserializePayload_MismatchedDtoType_ThrowsJsonException()
    {
        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.CreatePacket(
                MessageType.ChatSend,
                new DisconnectPayload(),
                SampleRequestId));

        Packet loginPacket = PacketSerializer.CreatePacket(
            MessageType.LoginRequest,
            new LoginRequest { Username = "member01", Password = "Password123" },
            SampleRequestId);

        Assert.ThrowsExactly<JsonException>(() =>
            PacketSerializer.DeserializePayload<ChatSendRequest>(loginPacket));
    }

    [TestMethod]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"{REQ}","payload":{"receiverId":"{UID}","content":"ok"}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"{REQ}","payload":{"unexpected":123}}""")]
    [DataRow("""{"version":99,"type":"CHAT_SEND","requestId":"{REQ}","payload":{}}""")]
    [DataRow("""{"version":1,"type":"PING","requestId":"{REQ}","payload":{}}""")]
    public void TryExtractRequestId_ValidEnvelopeWithBrokenPayloadVersionOrType_ReturnsTrue(string template)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(ExpandTokens(template));

        bool extracted = PacketSerializer.TryExtractRequestId(bytes, out Guid actualRequestId);

        Assert.IsTrue(extracted);
        Assert.AreEqual(SampleRequestId, actualRequestId);
    }

    [TestMethod]
    [DataRow("{ malformed")]
    [DataRow("[]")]
    [DataRow("\"primitive-string\"")]
    [DataRow("""{"version":1,"type":"DISCONNECT","payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":null,"payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"not-a-guid","payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":"00000000-0000-0000-0000-000000000000","payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","requestId":12345,"payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","RequestId":"{REQ}","payload":{}}""")]
    [DataRow("""{"version":1,"requestId":"{REQ}","requestId":"{REQ}","payload":{}}""")]
    [DataRow("""{"version":1,"requestId":"{REQ}","REQUESTID":"{UID}","payload":{}}""")]
    [DataRow("""{"version":1,"type":"CHAT_SEND","payload":{"requestId":"{REQ}"}}""")]
    public void TryExtractRequestId_InvalidMissingOrAmbiguous_ReturnsFalseAndEmptyGuid(string template)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(ExpandTokens(template));

        bool extracted = PacketSerializer.TryExtractRequestId(bytes, out Guid actualRequestId);

        Assert.IsFalse(extracted);
        Assert.AreEqual(Guid.Empty, actualRequestId);
    }

    [TestMethod]
    public void TryExtractRequestId_EmptyOrOversizedPayload_ReturnsFalseAndEmptyGuid()
    {
        Assert.IsFalse(PacketSerializer.TryExtractRequestId(ReadOnlySpan<byte>.Empty, out Guid emptyId));
        Assert.AreEqual(Guid.Empty, emptyId);

        byte[] oversized = new byte[ProtocolConstants.MaxPayloadSize + 1];
        Assert.IsFalse(PacketSerializer.TryExtractRequestId(oversized, out Guid oversizedId));
        Assert.AreEqual(Guid.Empty, oversizedId);
    }

    [TestMethod]
    public void TryExtractRequestId_InvalidUtf8Bytes_ReturnsFalseAndEmptyGuid()
    {
        byte[] invalidRaw = [0xFF, 0xFE, 0xFD];
        Assert.IsFalse(PacketSerializer.TryExtractRequestId(invalidRaw, out Guid id1));
        Assert.AreEqual(Guid.Empty, id1);

        byte[] badUtf8 = [0xC3, 0x28];

        byte[] badKeyPrefix = Encoding.UTF8.GetBytes("{\"");
        byte[] badKeySuffix = Encoding.UTF8.GetBytes("\":\"x\",\"requestId\":\"" + SampleRequestIdText + "\"}");
        byte[] badKeyPayload = [.. badKeyPrefix, .. badUtf8, .. badKeySuffix];
        Assert.IsFalse(PacketSerializer.TryExtractRequestId(badKeyPayload, out Guid id2));
        Assert.AreEqual(Guid.Empty, id2);

        byte[] badValuePrefix = Encoding.UTF8.GetBytes("{\"requestId\":\"");
        byte[] badValueSuffix = Encoding.UTF8.GetBytes("\"}");
        byte[] badValuePayload = [.. badValuePrefix, .. badUtf8, .. badValueSuffix];
        Assert.IsFalse(PacketSerializer.TryExtractRequestId(badValuePayload, out Guid id3));
        Assert.AreEqual(Guid.Empty, id3);
    }

    private static string ExpandTokens(string template)
    {
        return template
            .Replace("{REQ}", SampleRequestIdText, StringComparison.Ordinal)
            .Replace("{UID}", SampleUserIdText, StringComparison.Ordinal);
    }

    private static string[] GetStringConstants(Type type)
    {
        return type
            .GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
            .Where(f => f.IsLiteral && !f.IsInitOnly && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToArray();
    }
}