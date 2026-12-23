namespace Chat.Server.Accounts;

public sealed class LoginRateLimiter
{
    private readonly object _lock = new();
    private readonly Dictionary<string, List<DateTime>> _attempts = new(
        StringComparer.OrdinalIgnoreCase);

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
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        lock (_lock)
        {
            DateTime now = DateTime.UtcNow;
            RemoveExpiredAttempts(username, now);

            return _attempts.TryGetValue(username, out var attempts)
                && attempts.Count >= _maxAttempts;
        }
    }

    public void RecordFailedAttempt(string username)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        lock (_lock)
        {
            DateTime now = DateTime.UtcNow;
            RemoveExpiredAttempts(username, now);

            if (!_attempts.TryGetValue(username, out var attempts))
            {
                attempts = [];
                _attempts[username] = attempts;
            }

            attempts.Add(now);
        }
    }

    public void Reset(string username)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);

        lock (_lock)
        {
            _attempts.Remove(username);
        }
    }

    private void RemoveExpiredAttempts(string username, DateTime now)
    {
        if (!_attempts.TryGetValue(username, out var attempts))
            return;

        attempts.RemoveAll(time => now - time >= _window);

        if (attempts.Count == 0)
            _attempts.Remove(username);
    }
}