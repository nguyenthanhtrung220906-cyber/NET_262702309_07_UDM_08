using System.Net;
using System.Net.Sockets;
using Chat.Shared.Protocol;

namespace Chat.Server.Sessions;

public sealed class ClientSession : IDisposable
{
    private readonly object _stateLock = new();
    private int _closed;
    private Guid? _userId;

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
    }

    // Mã kết nối của phiên
    public Guid ConnectionId { get; }

    // Socket của Client
    public TcpClient TcpClient { get; }

    // Luồng nhận gửi dữ liệu
    public NetworkStream NetworkStream { get; }

    // Địa chỉ Client
    public IPEndPoint? RemoteEndPoint { get; }

    // Khóa gửi packet, mỗi phiên gửi từng frame một
    public SemaphoreSlim SendLock { get; } = new(1, 1);

    // Phiên đã đóng chưa
    public bool IsClosed =>
        Volatile.Read(ref _closed) != 0;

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

    // Phiên đã xác thực chưa
    public bool IsAuthenticated
    {
        get
        {
            lock (_stateLock)
            {
                return _userId.HasValue;
            }
        }
    }

    // Chỉ SessionManager gọi hàm này
    internal bool TryMarkAuthenticated(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            return false;
        }

        lock (_stateLock)
        {
            if (IsClosed || _userId.HasValue)
            {
                return false;
            }

            _userId = userId;
            return true;
        }
    }

    // Xóa trạng thái xác thực khi giải phóng tài khoản
    internal void ClearAuthentication()
    {
        lock (_stateLock)
        {
            _userId = null;
        }
    }

    // Gửi packet an toàn đến Client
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

    // Đóng phiên
    public void Close()
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        try
        {
            NetworkStream.Dispose();
        }
        catch
        {
            // Bỏ qua
        }

        try
        {
            TcpClient.Dispose();
        }
        catch
        {
            // Bỏ qua
        }
    }

    public void Dispose()
    {
        Close();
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