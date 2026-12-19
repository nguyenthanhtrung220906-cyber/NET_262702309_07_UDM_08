namespace Chat.Server.Accounts;

/// <summary>
/// Limits failed login attempts by username or IP address
/// using a rolling time window.
/// </summary>
public sealed class LoginRateLimiter
{
    private readonly object _lock = new();
    private readonly Dictionary<string, Queue<DateTime>> _failedAttempts = [];

    private readonly int _maxAttempts;
    private readonly TimeSpan _window;

    public LoginRateLimiter(
        int maxAttempts = 5,
        TimeSpan? window = null)
    {
        if (maxAttempts <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        _maxAttempts = maxAttempts;
        _window = window ?? TimeSpan.FromSeconds(60);
    }

    public bool IsBlocked(string username, string ipAddress)
    {
        lock (_lock)
        {
            return IsKeyBlocked("user:" + username.ToUpperInvariant())
                || IsKeyBlocked("ip:" + ipAddress);
        }
    }

    public void RecordFailedAttempt(string username, string ipAddress)
    {
        lock (_lock)
        {
            Record("user:" + username.ToUpperInvariant());
            Record("ip:" + ipAddress);
        }
    }

    public void Reset(string username, string ipAddress)
    {
        lock (_lock)
        {
            _failedAttempts.Remove("user:" + username.ToUpperInvariant());
            _failedAttempts.Remove("ip:" + ipAddress);
        }
    }

    public void ResetUsername(string username)
    {
        lock (_lock)
        {
            _failedAttempts.Remove("user:" + username.ToUpperInvariant());
        }
    }

    private bool IsKeyBlocked(string key)
    {
        RemoveExpiredAttempts(key);

        return _failedAttempts.TryGetValue(key, out var attempts)
            && attempts.Count >= _maxAttempts;
    }

    private void Record(string key)
    {
        RemoveExpiredAttempts(key);

        if (!_failedAttempts.TryGetValue(key, out var attempts))
        {
            attempts = new Queue<DateTime>();
            _failedAttempts[key] = attempts;
        }

        attempts.Enqueue(DateTime.UtcNow);
    }

    private void RemoveExpiredAttempts(string key)
    {
        if (!_failedAttempts.TryGetValue(key, out var attempts))
            return;

        DateTime cutoff = DateTime.UtcNow - _window;

        while (attempts.Count > 0 && attempts.Peek() <= cutoff)
            attempts.Dequeue();

        if (attempts.Count == 0)
            _failedAttempts.Remove(key);
    }
}