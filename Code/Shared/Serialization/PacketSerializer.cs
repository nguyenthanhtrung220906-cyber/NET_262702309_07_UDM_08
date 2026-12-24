using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Shared.Serialization;

// Chuyen doi va kiem tra cau truc packet JSON
public static class PacketSerializer
{
    private static readonly JsonSerializerOptions Options =
        CreateOptions();

    // Cau hinh JSON dung chung
    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = false,
            UnmappedMemberHandling =
                JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true,
            AllowDuplicateProperties = false,
            DefaultIgnoreCondition =
                JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = false
        };

        options.Converters.Add(new MessageKindConverter());
        options.Converters.Add(new UtcDateTimeOffsetConverter());

        return options;
    }

    // Tao packet tu DTO
    public static Packet CreatePacket<TPayload>(
        string type,
        TPayload payload,
        Guid? requestId = null)
        where TPayload : class
    {
        ArgumentNullException.ThrowIfNull(payload);

        Type expectedType = GetPayloadType(type);

        if (payload.GetType() != expectedType)
        {
            throw new JsonException(
                "Payload type does not match packet type.");
        }

        var packet = new Packet
        {
            Version = ProtocolConstants.Version,
            Type = type,
            RequestId = requestId,
            Payload = JsonSerializer.SerializeToElement(
                payload,
                expectedType,
                Options)
        };

        ValidatePacket(packet);

        return packet;
    }

    // Chuyen packet thanh JSON UTF-8
    public static byte[] Serialize(Packet packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        ValidatePacket(packet);

        byte[] data = JsonSerializer.SerializeToUtf8Bytes(
            packet,
            Options);

        ValidateSize(data.Length);

        return data;
    }

    // Chuyen JSON UTF-8 thanh packet
    public static Packet Deserialize(ReadOnlySpan<byte> data)
    {
        ValidateSize(data.Length);

        if (!Utf8.IsValid(data))
        {
            throw new JsonException(
                "Payload contains invalid UTF-8 bytes.");
        }

        Packet packet =
            JsonSerializer.Deserialize<Packet>(data, Options)
            ?? throw new JsonException("Packet cannot be null.");

        ValidatePacket(packet);

        return packet;
    }

    // Trich xuat RequestId khi packet khong the deserialize
    public static bool TryExtractRequestId(
        ReadOnlySpan<byte> data,
        out Guid requestId)
    {
        requestId = Guid.Empty;

        // Khong phan tich du lieu vuot gioi han giao thuc hoac UTF-8 khong hop le
        if (data.Length < ProtocolConstants.MinPayloadSize
            || data.Length > ProtocolConstants.MaxPayloadSize
            || !Utf8.IsValid(data))
        {
            return false;
        }

        try
        {
            using JsonDocument document =
                JsonDocument.Parse(data.ToArray());

            JsonElement root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            bool found = false;
            Guid candidate = Guid.Empty;

            foreach (JsonProperty property
                     in root.EnumerateObject())
            {
                // Tu choi ten RequestId sai quy tac camelCase
                if (!property.NameEquals("requestId"))
                {
                    if (string.Equals(
                        property.Name,
                        "requestId",
                        StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }

                    continue;
                }

                // Khong chap nhan RequestId trung lap
                if (found)
                {
                    return false;
                }

                found = true;

                // RequestId phai la GUID hop le
                if (property.Value.ValueKind
                        != JsonValueKind.String
                    || !property.Value.TryGetGuid(
                        out candidate)
                    || candidate == Guid.Empty)
                {
                    return false;
                }
            }

            if (!found)
            {
                return false;
            }

            requestId = candidate;

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (InvalidOperationException ex)
            when (ex.InnerException is DecoderFallbackException)
        {
            return false;
        }
    }

    // Chuyen payload JSON thanh DTO tuong ung
    public static TPayload DeserializePayload<TPayload>(
        Packet packet)
        where TPayload : class
    {
        ArgumentNullException.ThrowIfNull(packet);

        ValidateEnvelope(packet);

        Type expectedType = GetPayloadType(packet.Type);

        if (typeof(TPayload) != expectedType)
        {
            throw new JsonException(
                "Requested DTO does not match packet type.");
        }

        return (TPayload)ReadPayload(packet, expectedType);
    }

    // Kiem tra envelope va payload
    private static void ValidatePacket(Packet packet)
    {
        ValidateEnvelope(packet);

        Type payloadType = GetPayloadType(packet.Type);

        ReadPayload(packet, payloadType);
    }

    // Kiem tra cac truong bao ngoai
    private static void ValidateEnvelope(Packet packet)
    {
        if (packet.Version != ProtocolConstants.Version)
        {
            throw new NotSupportedException(
                ErrorCodes.UnsupportedVersion);
        }

        if (string.IsNullOrWhiteSpace(packet.Type))
        {
            throw new JsonException("Packet type is required.");
        }

        if (packet.Payload.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException(
                "Payload must be a JSON object.");
        }

        if (packet.RequestId == Guid.Empty)
        {
            throw new JsonException(
                "RequestId cannot be an empty GUID.");
        }

        if (RequiresRequestId(packet.Type)
            && packet.RequestId is null)
        {
            throw new JsonException(
                "RequestId is required for this packet type.");
        }
    }

    // Doc va kiem tra DTO theo schema
    private static object ReadPayload(
        Packet packet,
        Type payloadType)
    {
        try
        {
            ValidateUniqueProperties(packet.Payload);
        }
        catch (InvalidOperationException ex)
            when (ex.InnerException is DecoderFallbackException)
        {
            throw new JsonException(
                "Payload contains invalid Unicode text.",
                ex);
        }

        object payload = packet.Payload.Deserialize(
            payloadType,
            Options)
            ?? throw new JsonException("Payload cannot be null.");

        // Nullable annotations khong kiem tra phan tu mang
        if (payload is UserListPayload userList)
        {
            foreach (UserInfo user in userList.Users)
            {
                if (user is null)
                {
                    throw new JsonException(
                        "Users cannot contain null elements.");
                }
            }
        }

        // Kiem tra cau truc ReplyInfo theo MessageKind
        if (payload is AckPayload ack)
        {
            ValidateChatMessage(ack.Message);
        }
        else if (payload is ChatReceivePayload receive)
        {
            ValidateChatMessage(receive.Message);
        }

        return payload;
    }

    private static void ValidateChatMessage(ChatMessage message)
    {
        if (message.Kind == MessageKind.Reply)
        {
            if (message.ReplyInfo is null)
            {
                throw new JsonException(
                    "Reply messages require ReplyInfo.");
            }
        }
        else if (message.ReplyInfo is not null)
        {
            throw new JsonException(
                "Only Reply messages can contain ReplyInfo.");
        }
    }

    // Tu choi ten thuoc tinh trung lap trong payload
    private static void ValidateUniqueProperties(
        JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(
                StringComparer.Ordinal);

            foreach (JsonProperty property
                     in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw new JsonException(
                        "Duplicate JSON property.");
                }

                ValidateUniqueProperties(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item
                     in element.EnumerateArray())
            {
                ValidateUniqueProperties(item);
            }
        }
    }

    // Kiem tra kich thuoc JSON theo byte
    private static void ValidateSize(int size)
    {
        if (size < ProtocolConstants.MinPayloadSize
            || size > ProtocolConstants.MaxPayloadSize)
        {
            throw new JsonException(
                "JSON payload size is outside allowed limits.");
        }
    }

    // Cac packet can RequestId de doi chieu phan hoi
    private static bool RequiresRequestId(string type)
    {
        return type is
            MessageType.LoginRequest
            or MessageType.LoginOk
            or MessageType.ProfileSetupRequest
            or MessageType.ProfileOk
            or MessageType.SearchUserRequest
            or MessageType.SearchUserResult
            or MessageType.ChatSend
            or MessageType.ReplySend
            or MessageType.ForwardSend;
    }

    // Anh xa MessageType sang DTO
    private static Type GetPayloadType(string type)
    {
        return type switch
        {
            MessageType.LoginRequest =>
                typeof(LoginRequest),

            MessageType.LoginOk =>
                typeof(LoginOkResponse),

            MessageType.ProfileSetupRequest =>
                typeof(ProfileSetupRequest),

            MessageType.ProfileOk =>
                typeof(ProfileOkResponse),

            MessageType.SearchUserRequest =>
                typeof(SearchUserRequest),

            MessageType.SearchUserResult =>
                typeof(UserSearchResult),

            MessageType.UserList =>
                typeof(UserListPayload),

            MessageType.ChatSend =>
                typeof(ChatSendRequest),

            MessageType.ReplySend =>
                typeof(ReplySendRequest),

            MessageType.ForwardSend =>
                typeof(ForwardSendRequest),

            MessageType.ChatReceive =>
                typeof(ChatReceivePayload),

            MessageType.Ack =>
                typeof(AckPayload),

            MessageType.Error =>
                typeof(ErrorPayload),

            MessageType.Disconnect =>
                typeof(DisconnectPayload),

            MessageType.ServerShutdown =>
                typeof(ServerShutdownPayload),

            _ => throw new NotSupportedException(
                ErrorCodes.UnsupportedType)
        };
    }

    // Chi chap nhan Text, Reply va Forward dung ten
    private sealed class MessageKindConverter
        : JsonConverter<MessageKind>
    {
        public override MessageKind Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String)
            {
                throw new JsonException(
                    "MessageKind must be a string.");
            }

            return reader.GetString() switch
            {
                "Text" => MessageKind.Text,
                "Reply" => MessageKind.Reply,
                "Forward" => MessageKind.Forward,

                _ => throw new JsonException(
                    "Invalid MessageKind.")
            };
        }

        public override void Write(
            Utf8JsonWriter writer,
            MessageKind value,
            JsonSerializerOptions options)
        {
            string name = value switch
            {
                MessageKind.Text => "Text",
                MessageKind.Reply => "Reply",
                MessageKind.Forward => "Forward",

                _ => throw new JsonException(
                    "Invalid MessageKind.")
            };

            writer.WriteStringValue(name);
        }
    }

    // Chuan hoa thoi gian UTC
    private sealed class UtcDateTimeOffsetConverter
        : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.String
                || !reader.TryGetDateTimeOffset(
                    out DateTimeOffset value))
            {
                throw new JsonException(
                    "Invalid DateTimeOffset.");
            }

            string? text = reader.GetString();

            if (text is null
                || (!text.EndsWith(
                        "Z", StringComparison.Ordinal)
                    && !text.EndsWith(
                        "+00:00", StringComparison.Ordinal))
                || value.Offset != TimeSpan.Zero)
            {
                throw new JsonException(
                    "Timestamp must use UTC.");
            }

            return value;
        }

        public override void Write(
            Utf8JsonWriter writer,
            DateTimeOffset value,
            JsonSerializerOptions options)
        {
            writer.WriteStringValue(value.ToUniversalTime());
        }
    }
}