namespace Chat.Server.Accounts;

/// <summary>
/// Stores server-side account information.
/// </summary>
public sealed class AccountRecord
{
    public Guid UserId { get; set; }

    public string Uid { get; set; } = string.Empty;

    public string Username { get; set; } = string.Empty;

    public byte[] PasswordSalt { get; set; } = [];

    public byte[] PasswordHash { get; set; } = [];

    public int PasswordIterations { get; set; }

    public string DisplayName { get; set; } = string.Empty;

    public int AvatarId { get; set; }

    public bool ProfileCompleted { get; set; }
}