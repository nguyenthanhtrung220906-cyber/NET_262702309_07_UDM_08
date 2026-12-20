namespace Chat.Shared.Protocol;

// Cac ma loi chuan duoc su dung trong giao thuc
public static class ErrorCodes
{
    // Protocol
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string UnsupportedVersion = "UNSUPPORTED_VERSION";
    public const string UnsupportedType = "UNSUPPORTED_TYPE";

    // Authentication
    public const string NotAuthenticated = "NOT_AUTHENTICATED";
    public const string AlreadyAuthenticated = "ALREADY_AUTHENTICATED";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccountInUse = "ACCOUNT_IN_USE";
    public const string LoginRateLimit = "LOGIN_RATE_LIMIT";

    // Profile
    public const string InvalidName = "INVALID_NAME";
    public const string InvalidAvatar = "INVALID_AVATAR";
    public const string ProfileRequired = "PROFILE_REQUIRED";
    public const string ProfileAlreadyCompleted = "PROFILE_ALREADY_COMPLETED";

    // User and recipient
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string InvalidReceiver = "INVALID_RECEIVER";
    public const string InvalidUid = "INVALID_UID";
    public const string UserOffline = "USER_OFFLINE";

    // Messaging
    public const string EmptyMessage = "EMPTY_MESSAGE";
    public const string MessageTooLong = "MESSAGE_TOO_LONG";
    public const string InvalidContent = "INVALID_CONTENT";

    // Reply and Forward
    public const string MessageNotFound = "MESSAGE_NOT_FOUND";
    public const string AccessDenied = "ACCESS_DENIED";
    public const string InvalidConversation = "INVALID_CONVERSATION";

    // Server and system
    public const string ServerFull = "SERVER_FULL";
    public const string ServerBusy = "SERVER_BUSY";
    public const string DeliveryUncertain = "DELIVERY_UNCERTAIN";
    public const string InternalError = "INTERNAL_ERROR";
    public const string StorageError = "STORAGE_ERROR";
}
