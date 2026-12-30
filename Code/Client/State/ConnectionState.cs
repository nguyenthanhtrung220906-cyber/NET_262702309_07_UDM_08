namespace Chat.Client.State;

public enum ConnectionState
{
    Disconnected = 0,
    Connecting = 1,
    Authenticating = 2,
    SettingUpProfile = 3,
    Connected = 4,
    Disconnecting = 5
}