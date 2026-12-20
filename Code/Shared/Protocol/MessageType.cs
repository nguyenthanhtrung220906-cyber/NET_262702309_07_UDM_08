namespace Chat.Shared.Protocol;

// Cac loai packet duoc su dung trong giao thuc
public static class MessageType
{
    // Authentication
    public const string LoginRequest = "LOGIN_REQUEST";
    public const string LoginOk = "LOGIN_OK";

    // Profile
    public const string ProfileSetupRequest = "PROFILE_SETUP_REQUEST";
    public const string ProfileOk = "PROFILE_OK";

    // User management
    public const string UserList = "USER_LIST";
    public const string SearchUserRequest = "SEARCH_USER_REQUEST";
    public const string SearchUserResult = "SEARCH_USER_RESULT";

    // Messaging
    public const string ChatSend = "CHAT_SEND";
    public const string ReplySend = "REPLY_SEND";
    public const string ForwardSend = "FORWARD_SEND";
    public const string ChatReceive = "CHAT_RECEIVE";

    // Response
    public const string Ack = "ACK";
    public const string Error = "ERROR";

    // Connection lifecycle
    public const string Disconnect = "DISCONNECT";
    public const string ServerShutdown = "SERVER_SHUTDOWN";
}
