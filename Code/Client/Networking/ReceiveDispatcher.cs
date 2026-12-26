using Chat.Shared.Protocol;

namespace Chat.Client.Networking;

public sealed class ReceiveDispatcher
{
    public event Action<Packet>? PacketReceived;
    public event Action<Packet>? AckReceived;
    public event Action<Packet>? ErrorReceived;
    public event Action<Packet>? AuthPacketReceived;
    public event Action<Packet>? ChatPacketReceived;
    public event Action<Packet>? UserListReceived;
    public event Action<Packet>? SearchPacketReceived;
    public event Action<Packet>? SystemPacketReceived;

    public void Dispatch(Packet packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        PacketReceived?.Invoke(packet);

        if (string.IsNullOrWhiteSpace(packet.Type))
            return;

        switch (packet.Type.Trim())
        {
            case MessageType.Ack:
                AckReceived?.Invoke(packet);
                break;

            case MessageType.Error:
                ErrorReceived?.Invoke(packet);
                break;

            case MessageType.LoginOk:
            case MessageType.ProfileOk:
                AuthPacketReceived?.Invoke(packet);
                break;

            case MessageType.ChatReceive:
                ChatPacketReceived?.Invoke(packet);
                break;

            case MessageType.UserList:
                UserListReceived?.Invoke(packet);
                break;

            case MessageType.SearchUserResult:
                SearchPacketReceived?.Invoke(packet);
                break;

            case MessageType.ServerShutdown:
                SystemPacketReceived?.Invoke(packet);
                break;
        }
    }
}