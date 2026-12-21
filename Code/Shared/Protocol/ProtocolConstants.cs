namespace Chat.Shared.Protocol;

//cac hang so ky thuat dung chung cua he thong
public static class ProtocolConstants
{
    // Protocol
    public const int Version = 1;

    // Message framing
    public const int HeaderSize = 4;
    public const int MinPayloadSize = 1;
    public const int MaxPayloadSize = 65_536;

    // Display name and message
    public const int MinDisplayNameLength = 1;
    public const int MaxDisplayNameLength = 30;
    public const int MaxMessageLength = 2_000;

    // Account
    public const int UidLength = 6;
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 30;
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 64;

    // Avatar
    public const int AvatarCount = 8;
    public const int MinAvatarId = 0;
    public const int MaxAvatarId = AvatarCount - 1;
    public const int DefaultAvatarId = 0;

    // System capacity
    public const int MaxConnections = 32;
    public const int ServerMessageCapacity = 5_000;
    public const int ClientMessageCapacity = 5_000;
    public const int ServerLogCapacity = 200;

    // Network timeouts
    public static readonly TimeSpan ConnectTimeout =
        TimeSpan.FromSeconds(5);

    public static readonly TimeSpan LoginTimeout =
        TimeSpan.FromSeconds(5);

    public static readonly TimeSpan FrameCompletionTimeout =
        TimeSpan.FromSeconds(10);

    // Thoi gian toi da cho quyen ghi vao socket
    public static readonly TimeSpan SendLockTimeout =
        TimeSpan.FromSeconds(5);

    public static readonly TimeSpan WriteTimeout =
        TimeSpan.FromSeconds(5);

    public static readonly TimeSpan RequestResponseTimeout =
        TimeSpan.FromSeconds(10);

    public static readonly TimeSpan ProfileSetupTimeout =
        TimeSpan.FromMinutes(5);

    // Login rate limit
    public const int MaxLoginAttempts = 5;

    public static readonly TimeSpan LoginRateLimitWindow =
        TimeSpan.FromSeconds(60);
}
