using System.Collections.Concurrent;
using Chat.Server.Sessions;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Server.Networking;

// Hàm xử lý một loại packet
public delegate Task PacketHandler(
    ClientSession session,
    Packet packet,
    CancellationToken cancellationToken);

public sealed class MessageDispatcher
{
    private readonly SessionManager _sessionManager;

    private readonly ConcurrentDictionary<
        string,
        PacketHandler> _handlers =
        new(StringComparer.Ordinal);

    public MessageDispatcher(
        SessionManager sessionManager,
        IDictionary<string, PacketHandler>? handlers = null)
    {
        ArgumentNullException.ThrowIfNull(sessionManager);

        _sessionManager = sessionManager;

        if (handlers is not null)
        {
            foreach (KeyValuePair<
                         string,
                         PacketHandler> pair
                     in handlers)
            {
                RegisterHandler(
                    pair.Key,
                    pair.Value);
            }
        }
    }

    public SessionManager SessionManager =>
        _sessionManager;

    // Đăng ký Handler cho một MessageType
    public void RegisterHandler(
        string messageType,
        PacketHandler handler)
    {
        if (!IsClientRequestType(messageType))
        {
            throw new ArgumentException(
                "MessageType không phải packet Client gửi lên.",
                nameof(messageType));
        }

        ArgumentNullException.ThrowIfNull(handler);

        _handlers[messageType] = handler;
    }

    public bool HasHandler(string messageType)
    {
        return _handlers.ContainsKey(messageType);
    }

    // Xử lý packet đã nhận từ Client
    public async Task<bool> DispatchAsync(
        ClientSession session,
        Packet packet,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(packet);

        if (session.IsClosed)
        {
            return false;
        }

        // Kiểm tra version giao thức
        if (packet.Version != ProtocolConstants.Version)
        {
            await SendErrorAsync(
                session,
                ErrorCodes.UnsupportedVersion,
                "Phiên bản giao thức không được hỗ trợ.",
                packet.RequestId,
                cancellationToken);

            // Version không hỗ trợ thì đóng kết nối
            return false;
        }

        // Client chủ động ngắt kết nối
        if (packet.Type == MessageType.Disconnect)
        {
            return false;
        }

        // Client không được gửi packet của Server
        if (!IsClientRequestType(packet.Type))
        {
            await SendErrorAsync(
                session,
                ErrorCodes.UnsupportedType,
                "Loại packet không được hỗ trợ.",
                packet.RequestId,
                cancellationToken);

            return true;
        }

        // Kiểm tra trạng thái phiên
        string? stateErrorCode =
            GetStateErrorCode(session, packet.Type);

        if (stateErrorCode is not null)
        {
            await SendErrorAsync(
                session,
                stateErrorCode,
                GetStateErrorMessage(stateErrorCode),
                packet.RequestId,
                cancellationToken);

            return true;
        }

        // Tìm Handler
        if (!_handlers.TryGetValue(
                packet.Type,
                out PacketHandler? handler))
        {
            await SendErrorAsync(
                session,
                ErrorCodes.InternalError,
                "Handler chưa được đăng ký.",
                packet.RequestId,
                cancellationToken);

            return true;
        }

        try
        {
            await handler(
                session,
                packet,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch
        {
            await SendErrorAsync(
                session,
                ErrorCodes.InternalError,
                "Server xử lý yêu cầu thất bại.",
                packet.RequestId,
                cancellationToken);
        }

        return !session.IsClosed;
    }

    // Gửi packet ERROR, không làm lỗi luồng gọi
    public static async Task SendErrorAsync(
        ClientSession session,
        string code,
        string message,
        Guid? requestId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Packet packet =
                PacketSerializer.CreatePacket(
                    MessageType.Error,
                    new ErrorPayload
                    {
                        Code = code,
                        Message = message
                    },
                    requestId);

            await session.SendPacketAsync(
                packet,
                cancellationToken);
        }
        catch
        {
            // Không để lỗi gửi làm dừng Server
        }
    }

    // Các MessageType Client được phép gửi
    private static bool IsClientRequestType(
        string messageType)
    {
        return messageType is
            MessageType.LoginRequest
            or MessageType.ProfileSetupRequest
            or MessageType.SearchUserRequest
            or MessageType.ChatSend
            or MessageType.ReplySend
            or MessageType.ForwardSend;
    }

    // Kiểm tra trạng thái phiên trước khi gọi Handler
    private static string? GetStateErrorCode(
        ClientSession session,
        string messageType)
    {
        ClientSessionState state = session.State;

        return state switch
        {
            ClientSessionState.Connected =>
                messageType == MessageType.LoginRequest
                    ? null
                    : ErrorCodes.NotAuthenticated,

            ClientSessionState.Authenticated =>
                messageType switch
                {
                    MessageType.ProfileSetupRequest =>
                        null,

                    MessageType.LoginRequest =>
                        ErrorCodes.AlreadyAuthenticated,

                    _ => ErrorCodes.ProfileRequired
                },

            ClientSessionState.Ready =>
                messageType switch
                {
                    MessageType.LoginRequest =>
                        ErrorCodes.AlreadyAuthenticated,

                    MessageType.ProfileSetupRequest =>
                        ErrorCodes.ProfileAlreadyCompleted,

                    _ => null
                },

            _ => ErrorCodes.NotAuthenticated
        };
    }

    private static string GetStateErrorMessage(
        string code)
    {
        return code switch
        {
            ErrorCodes.NotAuthenticated =>
                "Phiên chưa được xác thực.",

            ErrorCodes.AlreadyAuthenticated =>
                "Phiên đã được xác thực.",

            ErrorCodes.ProfileRequired =>
                "Bạn cần hoàn tất thiết lập hồ sơ trước.",

            ErrorCodes.ProfileAlreadyCompleted =>
                "Hồ sơ đã được thiết lập.",

            _ =>
                "Yêu cầu không hợp lệ với trạng thái phiên hiện tại."
        };
    }
}