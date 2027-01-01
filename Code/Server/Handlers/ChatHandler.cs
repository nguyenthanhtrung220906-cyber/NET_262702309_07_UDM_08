using System.Text.Json;
using Chat.Server.Networking;
using Chat.Server.Sessions;
using Chat.Server.Storage;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Server.Handlers;

public enum MessageDeliveryResult
{
    Delivered,
    Rejected,
    StorageFailed,
    ServerBusy,
    DeliveryUncertain,
    Cancelled
}

public sealed class ChatHandler
{
    private readonly SessionManager _sessionManager;
    private readonly MessageStore _messageStore;

    public ChatHandler(
        SessionManager sessionManager,
        MessageStore messageStore)
    {
        ArgumentNullException.ThrowIfNull(sessionManager);
        ArgumentNullException.ThrowIfNull(messageStore);

        _sessionManager = sessionManager;
        _messageStore = messageStore;
    }

    public SessionManager SessionManager => _sessionManager;

    public MessageStore MessageStore => _messageStore;

    public async Task HandleAsync(
        ClientSession session,
        Packet packet,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(packet);

        ChatSendRequest request;

        try
        {
            request = PacketSerializer
                .DeserializePayload<ChatSendRequest>(packet);
        }
        catch (JsonException)
        {
            await SendErrorAsync(
                session,
                ErrorCodes.InvalidRequest,
                "Dữ liệu CHAT_SEND không hợp lệ.",
                packet.RequestId,
                cancellationToken);

            return;
        }

        if (!TryPrepare(
                session,
                request.ReceiverId,
                request.Content,
                out _,
                out string? errorCode))
        {
            await SendErrorAsync(
                session,
                errorCode ?? ErrorCodes.InvalidRequest,
                GetErrorMessage(
                    errorCode ?? ErrorCodes.InvalidRequest),
                packet.RequestId,
                cancellationToken);

            return;
        }

        ChatMessage message = CreateMessage(
            session,
            request.ReceiverId,
            request.Content,
            MessageKind.Text,
            null);

        await SendAndRouteAsync(
            session,
            packet.RequestId,
            message,
            cancellationToken);
    }

    public ChatMessage CreateMessage(
        ClientSession sender,
        Guid receiverId,
        string content,
        MessageKind kind = MessageKind.Text,
        ReplyInfo? replyInfo = null)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(content);

        if (!sender.IsReady
            || sender.UserId is null
            || sender.UserInfo is null)
        {
            throw new InvalidOperationException(
                "Phiên gửi chưa sẵn sàng để gửi tin nhắn.");
        }

        UserInfo senderInfo = sender.UserInfo;
        long sequence = _messageStore.NextSequence();

        return new ChatMessage
        {
            MessageId = Guid.NewGuid(),
            Sequence = sequence,
            SenderId = senderInfo.UserId,
            SenderName = senderInfo.DisplayName,
            SenderAvatarId = senderInfo.AvatarId,
            SenderUid = senderInfo.Uid,
            ReceiverId = receiverId,
            Content = content,
            SentAt = DateTimeOffset.UtcNow,
            Kind = kind,
            ReplyInfo = replyInfo
        };
    }

    public async Task<MessageDeliveryResult> SendAndRouteAsync(
        ClientSession sender,
        Guid? requestId,
        ChatMessage message,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(message);

        if (!TryPrepare(
                sender,
                message.ReceiverId,
                message.Content,
                out ClientSession? recipient,
                out string? errorCode)
            || recipient is null)
        {
            string code = errorCode ?? ErrorCodes.InvalidRequest;

            await SendErrorAsync(
                sender,
                code,
                GetErrorMessage(code),
                requestId,
                cancellationToken);

            return MessageDeliveryResult.Rejected;
        }

        if (message.MessageId == Guid.Empty
            || message.Sequence <= 0)
        {
            await SendErrorAsync(
                sender,
                ErrorCodes.InvalidRequest,
                "Bản ghi tin nhắn không hợp lệ.",
                requestId,
                cancellationToken);

            return MessageDeliveryResult.Rejected;
        }

        if (message.Kind == MessageKind.Reply
                && message.ReplyInfo is null
            || message.Kind != MessageKind.Reply
                && message.ReplyInfo is not null)
        {
            await SendErrorAsync(
                sender,
                ErrorCodes.InvalidRequest,
                "Thông tin Reply không hợp lệ.",
                requestId,
                cancellationToken);

            return MessageDeliveryResult.Rejected;
        }

        if (!_messageStore.TryAdd(message))
        {
            // Kho đầy và toàn bộ bản ghi đang bị giữ
            await SendErrorAsync(
                sender,
                ErrorCodes.ServerBusy,
                "Server đang bận, vui lòng thử lại sau.",
                requestId,
                cancellationToken);

            return MessageDeliveryResult.ServerBusy;
        }

        if (!_messageStore.TryAcquire(
                message.MessageId,
                out MessageStore.MessageLease? lease)
            || lease is null)
        {
            await SendErrorAsync(
                sender,
                ErrorCodes.StorageError,
                "Không thể giữ bản ghi tin nhắn.",
                requestId,
                cancellationToken);

            return MessageDeliveryResult.StorageFailed;
        }

        try
        {
            Packet receivePacket =
                PacketSerializer.CreatePacket(
                    MessageType.ChatReceive,
                    new ChatReceivePayload
                    {
                        Message = message
                    });

            try
            {
                await recipient.SendPacketAsync(
                    receivePacket,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                return MessageDeliveryResult.Cancelled;
            }
            catch
            {
                // Đóng phiên recipient vì stream có thể bị lỗi khung
                recipient.Close();

                // Gửi DELIVERY_UNCERTAIN về sender
                // Không để lỗi gửi làm ném exception
                try
                {
                    await SendErrorAsync(
                        sender,
                        ErrorCodes.DeliveryUncertain,
                        "Không xác định được kết quả gửi tin nhắn đến người nhận.",
                        requestId,
                        cancellationToken);
                }
                catch
                {
                    // Sender cũng có thể đã ngắt kết nối
                }

                // Không tự gửi lại tin
                return MessageDeliveryResult.DeliveryUncertain;
            }

            // Chỉ ACK sau khi ghi frame thành công
            Packet ackPacket =
                PacketSerializer.CreatePacket(
                    MessageType.Ack,
                    new AckPayload
                    {
                        Message = message
                    },
                    requestId);

            try
            {
                await sender.SendPacketAsync(
                    ackPacket,
                    cancellationToken);
            }
            catch
            {
                // Tin đã đến người nhận nhưng không gửi được ACK
            }

            return MessageDeliveryResult.Delivered;
        }
        finally
        {
            // Luôn giải phóng bản ghi
            lease.Dispose();
        }
    }

    private bool TryPrepare(
        ClientSession sender,
        Guid receiverId,
        string? content,
        out ClientSession? recipient,
        out string? errorCode)
    {
        recipient = null;

        errorCode = GetSenderStateError(sender);

        if (errorCode is not null)
        {
            return false;
        }

        if (receiverId == Guid.Empty
            || sender.UserId is Guid senderId
                && receiverId == senderId)
        {
            errorCode = ErrorCodes.InvalidReceiver;
            return false;
        }

        errorCode = ValidateContent(content);

        if (errorCode is not null)
        {
            return false;
        }

        if (!_sessionManager.TryGetReadySession(
                receiverId,
                out recipient)
            || recipient is null)
        {
            errorCode = ErrorCodes.UserOffline;
            return false;
        }

        return true;
    }

    private static string? GetSenderStateError(
        ClientSession sender)
    {
        if (sender.IsClosed || !sender.IsAuthenticated)
        {
            return ErrorCodes.NotAuthenticated;
        }

        if (!sender.IsReady)
        {
            return ErrorCodes.ProfileRequired;
        }

        if (sender.UserId is null
            || sender.UserInfo is null)
        {
            return ErrorCodes.NotAuthenticated;
        }

        return null;
    }

    private static string? ValidateContent(
        string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return ErrorCodes.EmptyMessage;
        }

        if (content.Length
            > ProtocolConstants.MaxMessageLength)
        {
            return ErrorCodes.MessageTooLong;
        }

        if (ContainsInvalidCharacter(content))
        {
            return ErrorCodes.InvalidContent;
        }

        return null;
    }

    private static bool ContainsInvalidCharacter(
        string content)
    {
        for (int i = 0; i < content.Length; i++)
        {
            char current = content[i];

            if (current == '\0')
            {
                return true;
            }

            if (char.IsControl(current)
                && current != '\r'
                && current != '\n'
                && current != '\t')
            {
                return true;
            }

            if (char.IsHighSurrogate(current))
            {
                if (i + 1 >= content.Length
                    || !char.IsLowSurrogate(
                        content[i + 1]))
                {
                    return true;
                }

                i++;
            }
            else if (char.IsLowSurrogate(current))
            {
                return true;
            }
        }

        return false;
    }

    private static string GetErrorMessage(string code)
    {
        return code switch
        {
            ErrorCodes.NotAuthenticated =>
                "Phiên chưa được xác thực.",

            ErrorCodes.ProfileRequired =>
                "Bạn cần hoàn tất thiết lập hồ sơ trước.",

            ErrorCodes.InvalidReceiver =>
                "Người nhận không hợp lệ.",

            ErrorCodes.EmptyMessage =>
                "Nội dung tin nhắn không được để trống.",

            ErrorCodes.MessageTooLong =>
                $"Nội dung tin nhắn tối đa "
                + $"{ProtocolConstants.MaxMessageLength} ký tự.",

            ErrorCodes.InvalidContent =>
                "Nội dung tin nhắn chứa ký tự không hợp lệ.",

            ErrorCodes.UserOffline =>
                "Người nhận đang offline.",

            ErrorCodes.ServerBusy =>
                "Server đang bận, vui lòng thử lại sau.",

            ErrorCodes.StorageError =>
                "Không thể lưu tin nhắn.",

            ErrorCodes.DeliveryUncertain =>
                "Không xác định được kết quả gửi tin nhắn.",

            _ =>
                "Yêu cầu không hợp lệ."
        };
    }

    private static Task SendErrorAsync(
        ClientSession session,
        string code,
        string message,
        Guid? requestId,
        CancellationToken cancellationToken)
    {
        return MessageDispatcher.SendErrorAsync(
            session,
            code,
            message,
            requestId,
            cancellationToken);
    }
}