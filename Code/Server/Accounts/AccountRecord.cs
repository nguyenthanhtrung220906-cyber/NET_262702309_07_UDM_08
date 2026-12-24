namespace Chat.Server.Accounts;

/// <summary>
/// Server-only persistent account record.
/// Never serialize this type into a network packet.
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