using System.Collections.Concurrent;

namespace Chat.Server.Sessions;

public sealed class SessionManager
{
    // Danh sách phiên theo ConnectionId
    private readonly ConcurrentDictionary<
        Guid,
        ClientSession> _sessions = new();

    // Tài khoản đang được giữ chỗ
    // Key: UserId, Value: ConnectionId
    private readonly ConcurrentDictionary<
        Guid,
        Guid> _accountReservations = new();

    // Khóa để giữ chỗ tài khoản nguyên tử
    private readonly object _accountLock = new();

    // Số phiên hiện tại
    public int Count => _sessions.Count;

    // Số tài khoản đang được giữ chỗ
    public int ReservedAccountCount =>
        _accountReservations.Count;

    // Đăng ký phiên mới
    public bool Register(ClientSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.IsClosed)
        {
            return false;
        }

        return _sessions.TryAdd(
            session.ConnectionId,
            session);
    }

    // Tìm phiên theo ConnectionId
    public bool TryGet(
        Guid connectionId,
        out ClientSession? session)
    {
        return _sessions.TryGetValue(
            connectionId,
            out session);
    }

    // Xóa phiên và giải phóng tài khoản
    public bool Remove(
        Guid connectionId,
        out ClientSession? session)
    {
        if (!_sessions.TryRemove(
                connectionId,
                out session))
        {
            return false;
        }

        lock (_accountLock)
        {
            Guid? userId = session.UserId;

            if (userId.HasValue
                && _accountReservations.TryGetValue(
                    userId.Value,
                    out Guid owner)
                && owner == connectionId)
            {
                _accountReservations.TryRemove(
                    userId.Value,
                    out _);
            }
        }

        session.Close();

        return true;
    }

    // Lấy toàn bộ phiên hiện tại
    public ClientSession[] GetAllSessions()
    {
        return _sessions.Values.ToArray();
    }

    // Giữ chỗ tài khoản và đánh dấu phiên đã xác thực
    public bool TryReserveAccount(
        Guid connectionId,
        Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        // Kiểm tra phiên bên trong lock để tránh race với Remove
        lock (_accountLock)
        {
            if (!_sessions.TryGetValue(
                    connectionId,
                    out ClientSession? session))
            {
                return false;
            }

            if (session.IsClosed)
            {
                return false;
            }

            // Tài khoản đã có phiên khác
            if (_accountReservations.ContainsKey(userId))
            {
                return false;
            }

            if (!_accountReservations.TryAdd(
                    userId,
                    connectionId))
            {
                return false;
            }

            if (!session.TryMarkAuthenticated(userId))
            {
                _accountReservations.TryRemove(
                    userId,
                    out _);

                return false;
            }

            return true;
        }
    }

    // Giải phóng tài khoản nhưng giữ phiên
    public bool TryReleaseAccount(Guid connectionId)
    {
        lock (_accountLock)
        {
            if (!_sessions.TryGetValue(
                    connectionId,
                    out ClientSession? session))
            {
                return false;
            }

            Guid? userId = session.UserId;

            if (!userId.HasValue)
            {
                return false;
            }

            if (!_accountReservations.TryGetValue(
                    userId.Value,
                    out Guid owner)
                || owner != connectionId)
            {
                return false;
            }

            bool removed = _accountReservations.TryRemove(
                userId.Value,
                out _);

            if (removed)
            {
                session.ClearAuthentication();
            }

            return removed;
        }
    }

    // Kiểm tra tài khoản đang được giữ chỗ chưa
    public bool IsAccountReserved(Guid userId)
    {
        return _accountReservations.ContainsKey(userId);
    }

    // Tìm phiên đã xác thực theo UserId
    public bool TryGetAuthenticatedSession(
        Guid userId,
        out ClientSession? session)
    {
        foreach (ClientSession candidate
                 in _sessions.Values)
        {
            if (!candidate.IsClosed
                && candidate.UserId == userId)
            {
                session = candidate;
                return true;
            }
        }

        session = null;
        return false;
    }
}