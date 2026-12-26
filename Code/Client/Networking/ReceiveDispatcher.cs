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

        if (string.IsNullOrWhiteSpace(packet.Type))
            return;

        switch (packet.Type.Trim().ToUpperInvariant())
        {
            case "ACK":
                AckReceived?.Invoke(packet);
                break;

            case "ERROR":
                ErrorReceived?.Invoke(packet);
                break;

            case "LOGIN_OK":
            case "PROFILE_OK":
                AuthPacketReceived?.Invoke(packet);
                break;

            case "CHAT_DELIVER":
            case "REPLY_DELIVER":
            case "FORWARD_DELIVER":
                ChatPacketReceived?.Invoke(packet);
                break;

            case "SEARCH_USER_RESULT":
                SearchPacketReceived?.Invoke(packet);
                break;

            case "SERVER_SHUTDOWN":
                SystemPacketReceived?.Invoke(packet);
                break;
        }
    }
}
