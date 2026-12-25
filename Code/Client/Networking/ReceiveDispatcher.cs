using Chat.Shared.Protocol;

namespace Chat.Client.Networking;

public sealed class ReceiveDispatcher
{
    public event Action<Packet>? PacketReceived;
    public event Action<Packet>? AckReceived;
    public event Action<Packet>? ErrorReceived;
    public event Action<Packet>? AuthPacketReceived;
    public event Action<Packet>? ChatPacketReceived;
    public event Action<Packet>? SearchPacketReceived;
    public event Action<Packet>? SystemPacketReceived;

    public void Dispatch(Packet packet)
    {
        ArgumentNullException.ThrowIfNull(packet);

        PacketReceived?.Invoke(packet);

        switch (packet.Type)
        {
            case PacketType.Ack:
                AckReceived?.Invoke(packet);
                break;

            case PacketType.Error:
                ErrorReceived?.Invoke(packet);
                break;

            case PacketType.LoginOk:
            case PacketType.ProfileOk:
                AuthPacketReceived?.Invoke(packet);
                break;

            case PacketType.ChatDeliver:
            case PacketType.ReplyDeliver:
            case PacketType.ForwardDeliver:
                ChatPacketReceived?.Invoke(packet);
                break;

            case PacketType.SearchUserResult:
                SearchPacketReceived?.Invoke(packet);
                break;

            case PacketType.ServerShutdown:
                SystemPacketReceived?.Invoke(packet);
                break;
        }
    }
}