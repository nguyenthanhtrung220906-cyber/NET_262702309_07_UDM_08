using System.Net;
using System.Net.Sockets;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Timer = System.Threading.Timer;

namespace Chat.Server.Sessions;

// Trạng thái của một phiên
public enum ClientSessionState
{
    Connected,      // Mới kết nối, chưa đăng nhập
    Authenticated,   // Đã đăng nhập, chưa ready
    Ready,           // Đã đăng nhập và hoàn tất hồ sơ
    Closed           // Đã đóng
}

public sealed class ClientSession : IDisposable
{
    private readonly object _stateLock = new();
    private readonly object _deadlineLock = new();

    private int _closed;
    private ClientSessionState _state =
        ClientSessionState.Connected;
    private Guid? _userId;
    private UserInfo? _userInfo;
    private Timer? _deadlineTimer;

    public ClientSession(
        Guid connectionId,
        TcpClient tcpClient)
    {
        if (connectionId == Guid.Empty)
        {
            throw new ArgumentException(
                "ConnectionId không hợp lệ.",
                nameof(connectionId));
        }

        ArgumentNullException.ThrowIfNull(tcpClient);

        ConnectionId = connectionId;
        TcpClient = tcpClient;
        NetworkStream = tcpClient.GetStream();
        RemoteEndPoint =
            TryGetRemoteEndPoint(tcpClient);

        // Bắt đầu đếm thời gian đăng nhập
        StartDeadline(
            ProtocolConstants.LoginTimeout,
            ClientSessionState.Connected);
    }

    public Guid ConnectionId { get; }

    public TcpClient TcpClient { get; }

    public NetworkStream NetworkStream { get; }

    public IPEndPoint? RemoteEndPoint { get; }

    // Khóa gửi packet của phiên
    public SemaphoreSlim SendLock { get; } = new(1, 1);

    // Phiên đã đóng chưa
    public bool IsClosed =>
        Volatile.Read(ref _closed) != 0;

    // Trạng thái phiên
    public ClientSessionState State
    {
        get
        {
            lock (_stateLock)
            {
                return _state;
            }
        }
    }

    // Đã xác thực chưa
    public bool IsAuthenticated
    {
        get
        {
            lock (_stateLock)
            {
                return _state
                    is ClientSessionState.Authenticated
                    or ClientSessionState.Ready;
            }
        }
    }

    // Đã ready chưa
    public bool IsReady
    {
        get
        {
            lock (_stateLock)
            {
                return _state
                    == ClientSessionState.Ready;
            }
        }
    }

    // UserId sau khi đăng nhập
    public Guid? UserId
    {
        get
        {
            lock (_stateLock)
            {
                return _userId;
            }
        }
    }

    // Thông tin công khai của người dùng
    public UserInfo? UserInfo
    {
        get
        {
            lock (_stateLock)
            {
                return _userInfo;
            }
        }
    }

    // Đánh dấu phiên đã xác thực
    internal bool TryMarkAuthenticated(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        lock (_stateLock)
        {
            if (_state != ClientSessionState.Connected)
            {
                return false;
            }

            _state = ClientSessionState.Authenticated;
            _userId = userId;
            _userInfo = null;

            // Bắt đầu đếm thời gian thiết lập hồ sơ
            StartDeadline(
                ProtocolConstants.ProfileSetupTimeout,
                ClientSessionState.Authenticated);

            return true;
        }
    }

    // Lưu thông tin công khai của người dùng
    internal bool TrySetUserInfo(UserInfo userInfo)
    {
        ArgumentNullException.ThrowIfNull(userInfo);

        lock (_stateLock)
        {
            if (_state != ClientSessionState.Authenticated)
            {
                return false;
            }

            if (_userId != userInfo.UserId)
            {
                return false;
            }

            _userInfo = userInfo;
            return true;
        }
    }

    // Chuyển sang trạng thái Ready
    internal bool TryMarkReady()
    {
        lock (_stateLock)
        {
            if (_state != ClientSessionState.Authenticated)
            {
                return false;
            }

            if (_userInfo is null)
            {
                return false;
            }

            _state = ClientSessionState.Ready;
            StopDeadline();

            return true;
        }
    }

    // Xóa trạng thái xác thực
    internal void ClearAuthentication()
    {
        lock (_stateLock)
        {
            if (_state == ClientSessionState.Closed)
            {
                return;
            }

            _state = ClientSessionState.Connected;
            _userId = null;
            _userInfo = null;

            StartDeadline(
                ProtocolConstants.LoginTimeout,
                ClientSessionState.Connected);
        }
    }

    // Gửi packet an toàn
    public async Task SendPacketAsync(
        Packet packet,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(packet);

        if (IsClosed)
        {
            throw new ObjectDisposedException(
                nameof(ClientSession));
        }

        bool acquired;

        try
        {
            acquired = await SendLock.WaitAsync(
                ProtocolConstants.SendLockTimeout,
                cancellationToken);
        }
        catch (ObjectDisposedException)
        {
            throw new ObjectDisposedException(
                nameof(ClientSession));
        }

        if (!acquired)
        {
            throw new TimeoutException(
                "Không thể lấy SendLock trong thời gian cho phép.");
        }

        try
        {
            if (IsClosed)
            {
                throw new ObjectDisposedException(
                    nameof(ClientSession));
            }

            await FrameCodec.WritePacketAsync(
                NetworkStream,
                packet,
                ProtocolConstants.WriteTimeout,
                cancellationToken);
        }
        finally
        {
            SendLock.Release();
        }
    }

    // Đóng phiên và giải phóng stream/socket
    public void Close()
    {
        lock (_stateLock)
        {
            if (_state == ClientSessionState.Closed)
            {
                return;
            }

            _state = ClientSessionState.Closed;
            Volatile.Write(ref _closed, 1);
        }

        DisposeResources();
    }

    public void Dispose()
    {
        Close();
    }

    // Hết thời hạn phiên
    private void OnDeadline(
        ClientSessionState expectedState)
    {
        lock (_stateLock)
        {
            if (_state != expectedState)
            {
                return;
            }

            _state = ClientSessionState.Closed;
            Volatile.Write(ref _closed, 1);
        }

        DisposeResources();
    }

    private void StartDeadline(
        TimeSpan timeout,
        ClientSessionState expectedState)
    {
        lock (_deadlineLock)
        {
            _deadlineTimer?.Dispose();

            _deadlineTimer = new Timer(
                _ => OnDeadline(expectedState),
                null,
                timeout,
                Timeout.InfiniteTimeSpan);
        }
    }

    private void StopDeadline()
    {
        lock (_deadlineLock)
        {
            _deadlineTimer?.Dispose();
            _deadlineTimer = null;
        }
    }

    private void DisposeResources()
    {
        StopDeadline();

        try
        {
            NetworkStream.Dispose();
        }
        catch
        {
            // Bỏ qua lỗi socket đã đóng
        }

        try
        {
            TcpClient.Dispose();
        }
        catch
        {
            // Bỏ qua lỗi socket đã đóng
        }
    }

    private static IPEndPoint?
        TryGetRemoteEndPoint(TcpClient tcpClient)
    {
        try
        {
            return tcpClient.Client.RemoteEndPoint
                as IPEndPoint;
        }
        catch
        {
            return null;
        }
    }
}