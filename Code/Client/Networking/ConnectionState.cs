namespace Chat.Client.Networking;

public enum ConnectionState
{
    Disconnected,
    Connecting,
    Authenticating,
    SettingUpProfile,
    Connected,
    Disconnecting
}