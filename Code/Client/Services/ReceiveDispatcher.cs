using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed class ReceiveDispatcher
{
    private long _lastUserListRevision = -1;

    public event Action<Guid?, LoginOkResponse>? LoginOkReceived;
    public event Action<Guid?, ProfileOkResponse>? ProfileOkReceived;
    public event Action<UserListPayload>? UserListReceived;
    public event Action<Guid?, UserSearchResult>? SearchUserResultReceived;
    public event Action<ChatReceivePayload>? ChatReceived;
    public event Action<Guid?, AckPayload>? AckReceived;
    public event Action<Guid?, ErrorPayload>? ErrorReceived;
    public event Action<ServerShutdownPayload>? ServerShutdownReceived;

    public long CurrentUserListRevision => Interlocked.Read(ref _lastUserListRevision);

    public void ResetSession()
    {
        Interlocked.Exchange(ref _lastUserListRevision, -1);
    }

    public void Dispatch(Packet packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        switch (packet.Type)
        {
            case MessageType.LoginOk:
                {
                    var payload = PacketSerializer.DeserializePayload<LoginOkResponse>(packet);
                    LoginOkReceived?.Invoke(packet.RequestId, payload);
                    break;
                }
            case MessageType.ProfileOk:
                {
                    var payload = PacketSerializer.DeserializePayload<ProfileOkResponse>(packet);
                    ProfileOkReceived?.Invoke(packet.RequestId, payload);
                    break;
                }
            case MessageType.UserList:
                {
                    var payload = PacketSerializer.DeserializePayload<UserListPayload>(packet);
                    long current = Interlocked.Read(ref _lastUserListRevision);
                    if (payload.Revision > current)
                    {
                        Interlocked.Exchange(ref _lastUserListRevision, payload.Revision);
                        UserListReceived?.Invoke(payload);
                    }
                    break;
                }
            case MessageType.SearchUserResult:
                {
                    var payload = PacketSerializer.DeserializePayload<UserSearchResult>(packet);
                    SearchUserResultReceived?.Invoke(packet.RequestId, payload);
                    break;
                }
            case MessageType.ChatReceive:
                {
                    var payload = PacketSerializer.DeserializePayload<ChatReceivePayload>(packet);
                    ChatReceived?.Invoke(payload);
                    break;
                }
            case MessageType.Ack:
                {
                    var payload = PacketSerializer.DeserializePayload<AckPayload>(packet);
                    AckReceived?.Invoke(packet.RequestId, payload);
                    break;
                }
            case MessageType.Error:
                {
                    var payload = PacketSerializer.DeserializePayload<ErrorPayload>(packet);
                    ErrorReceived?.Invoke(packet.RequestId, payload);
                    break;
                }
            case MessageType.ServerShutdown:
                {
                    var payload = PacketSerializer.DeserializePayload<ServerShutdownPayload>(packet);
                    ServerShutdownReceived?.Invoke(payload);
                    break;
                }
            default:
                throw new NotSupportedException(ErrorCodes.UnsupportedType);
        }
    }
}