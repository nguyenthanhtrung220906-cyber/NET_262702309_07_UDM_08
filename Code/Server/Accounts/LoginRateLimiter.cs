namespace Chat.Server.Accounts;

public sealed class LoginRateLimiter
{
    private readonly object _lock = new();

    private readonly Dictionary<string, List<DateTime>> _attempts =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly int _maxAttempts;
    private readonly TimeSpan _window;

    public LoginRateLimiter(
        int maxAttempts = Chat.Shared.Protocol.ProtocolConstants.MaxLoginAttempts,
        TimeSpan? window = null)
    {
        if (maxAttempts <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        _maxAttempts = maxAttempts;
        _window = window ??
            Chat.Shared.Protocol.ProtocolConstants.LoginRateLimitWindow;
    }

    public bool IsRateLimited(string username)
    {
        string key = NormalizeUsername(username);
        return IsRateLimitedByKey("username:" + key);
    }

    public bool IsIpRateLimited(string ipAddress)
    {
        string key = NormalizeIp(ipAddress);
        return IsRateLimitedByKey("ip:" + key);
    }

    public void RecordFailedAttempt(string username)
    {
        string key = NormalizeUsername(username);
        RecordFailedAttemptByKey("username:" + key);
    }

    public void RecordFailedIpAttempt(string ipAddress)
    {
        string key = NormalizeIp(ipAddress);
        RecordFailedAttemptByKey("ip:" + key);
    }

    public void Reset(string username)
    {
        string key = NormalizeUsername(username);

        lock (_lock)
        {
            _attempts.Remove("username:" + key);
        }
    }

    public void ResetIp(string ipAddress)
    {
        string key = NormalizeIp(ipAddress);

        lock (_lock)
        {
            _attempts.Remove("ip:" + key);
        }
    }

    private bool IsRateLimitedByKey(string key)
    {
        lock (_lock)
        {
            DateTime now = DateTime.UtcNow;
            RemoveExpiredAttempts(key, now);

            return _attempts.TryGetValue(key, out var attempts)
                && attempts.Count >= _maxAttempts;
        }
    }

    private void RecordFailedAttemptByKey(string key)
    {
        lock (_lock)
        {
            DateTime now = DateTime.UtcNow;
            RemoveExpiredAttempts(key, now);

            if (!_attempts.TryGetValue(key, out var attempts))
            {
                attempts = [];
                _attempts[key] = attempts;
            }

            attempts.Add(now);
        }
    }

    private void RemoveExpiredAttempts(string key, DateTime now)
    {
        if (!_attempts.TryGetValue(key, out var attempts))
            return;

        attempts.RemoveAll(time => now - time >= _window);

        if (attempts.Count == 0)
            _attempts.Remove(key);
    }

    private static string NormalizeUsername(string username)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        return username.Trim();
    }

    private static string NormalizeIp(string ipAddress)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ipAddress);
        return ipAddress.Trim();
    }
}