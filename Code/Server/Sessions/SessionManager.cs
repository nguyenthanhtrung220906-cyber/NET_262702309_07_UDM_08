using System.Collections.Concurrent;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Server.Sessions;

public sealed class SessionManager
{
    private readonly ConcurrentDictionary<
        Guid,
        ClientSession> _sessions = new();

    private readonly ConcurrentDictionary<
        Guid,
        Guid> _accountReservations = new();

    private readonly object _accountLock = new();

    // Khóa broadcast USER_LIST
    private readonly SemaphoreSlim _broadcastLock =
        new(1, 1);

    // Revision của danh sách online
    private long _revision;

    public int Count => _sessions.Count;

    public int ReservedAccountCount =>
        _accountReservations.Count;

    public long Revision =>
        Interlocked.Read(ref _revision);

    // Đăng ký phiên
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

    public bool TryGet(
        Guid connectionId,
        out ClientSession? session)
    {
        return _sessions.TryGetValue(
            connectionId,
            out session);
    }

    // Xóa phiên, giải phóng tài khoản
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

        bool wasReady = session.IsReady;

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

        if (wasReady)
        {
            _ = BroadcastUserListSafeAsync();
        }

        return true;
    }

    public ClientSession[] GetAllSessions()
    {
        return _sessions.Values.ToArray();
    }

    // Giữ chỗ tài khoản, đánh dấu đã xác thực
    public bool TryReserveAccount(
        Guid connectionId,
        Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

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

    // Lưu thông tin công khai của người dùng
    public bool TrySetUserInfo(
        Guid connectionId,
        UserInfo userInfo)
    {
        ArgumentNullException.ThrowIfNull(userInfo);

        if (userInfo.UserId == Guid.Empty)
        {
            return false;
        }

        if (!_sessions.TryGetValue(
                connectionId,
                out ClientSession? session))
        {
            return false;
        }

        return session.TrySetUserInfo(userInfo);
    }

    // Chuyển phiên sang Ready và broadcast danh sách online
    // Gọi sau khi đã gửi LOGIN_OK hoặc PROFILE_OK
    public bool TryMarkReady(Guid connectionId)
    {
        if (!_sessions.TryGetValue(
                connectionId,
                out ClientSession? session))
        {
            return false;
        }

        if (!session.TryMarkReady())
        {
            return false;
        }

        _ = BroadcastUserListSafeAsync();

        return true;
    }

    // Lưu UserInfo và chuyển Ready
    public bool TryMarkReady(
        Guid connectionId,
        UserInfo userInfo)
    {
        if (!TrySetUserInfo(connectionId, userInfo))
        {
            return false;
        }

        return TryMarkReady(connectionId);
    }

    // Giải phóng tài khoản nhưng giữ phiên
    public bool TryReleaseAccount(Guid connectionId)
    {
        bool wasReady = false;
        bool removed;

        lock (_accountLock)
        {
            if (!_sessions.TryGetValue(
                    connectionId,
                    out ClientSession? session))
            {
                return false;
            }

            wasReady = session.IsReady;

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

            removed = _accountReservations.TryRemove(
                userId.Value,
                out _);

            if (removed)
            {
                session.ClearAuthentication();
            }
        }

        if (removed && wasReady)
        {
            _ = BroadcastUserListSafeAsync();
        }

        return removed;
    }

    public bool IsAccountReserved(Guid userId)
    {
        return _accountReservations.ContainsKey(userId);
    }

    // Tìm phiên đã xác thực
    public bool TryGetAuthenticatedSession(
        Guid userId,
        out ClientSession? session)
    {
        foreach (ClientSession candidate
                 in _sessions.Values)
        {
            if (!candidate.IsClosed
                && candidate.IsAuthenticated
                && candidate.UserId == userId)
            {
                session = candidate;
                return true;
            }
        }

        session = null;
        return false;
    }

    // Tìm phiên Ready (đang online)
    public bool TryGetReadySession(
        Guid userId,
        out ClientSession? session)
    {
        foreach (ClientSession candidate
                 in _sessions.Values)
        {
            if (!candidate.IsClosed
                && candidate.IsReady
                && candidate.UserId == userId)
            {
                session = candidate;
                return true;
            }
        }

        session = null;
        return false;
    }

    public bool IsUserOnline(Guid userId)
    {
        return TryGetReadySession(userId, out _);
    }

    // Tạo snapshot và gửi USER_LIST cho các phiên Ready
    public async Task BroadcastUserListAsync(
        CancellationToken cancellationToken = default)
    {
        await _broadcastLock
            .WaitAsync(cancellationToken)
            .ConfigureAwait(false);

        try
        {
            ClientSession[] recipients =
                _sessions.Values
                    .Where(
                        session =>
                            session.IsReady
                            && !session.IsClosed)
                    .ToArray();

            if (recipients.Length == 0)
            {
                return;
            }

            UserInfo[] users =
                recipients
                    .Select(
                        session =>
                            session.UserInfo)
                    .Where(
                        user =>
                            user is not null)
                    .Cast<UserInfo>()
                    .OrderBy(
                        user => user.Uid,
                        StringComparer.Ordinal)
                    .ToArray();

            if (users.Length == 0)
            {
                return;
            }

            long revision =
                Interlocked.Increment(ref _revision);

            Packet packet =
                PacketSerializer.CreatePacket(
                    MessageType.UserList,
                    new UserListPayload
                    {
                        Revision = revision,
                        Users = users
                    });

            foreach (ClientSession recipient
                     in recipients)
            {
                try
                {
                    await recipient
                        .SendPacketAsync(
                            packet,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Lỗi một phiên không làm dừng broadcast
                }
            }
        }
        finally
        {
            _broadcastLock.Release();
        }
    }

    private async Task BroadcastUserListSafeAsync()
    {
        try
        {
            await BroadcastUserListAsync(
                CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch
        {
            // Bỏ qua lỗi broadcast
        }
    }
}