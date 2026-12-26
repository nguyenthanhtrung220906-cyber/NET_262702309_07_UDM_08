using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Chat.Server.Configuration;
using Chat.Server.Sessions;
using Chat.Server.State;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Server.Networking;

public sealed class TcpServerService : IAsyncDisposable
{
    // Tránh Start và Stop chạy cùng lúc
    private readonly object _lifecycleLock = new();

    // Cấu hình Server
    private readonly ServerConfig _config;

    // Quản lý phiên
    private readonly SessionManager _sessionManager;

    // Hàm xử lý phiên, SV-03 sẽ truyền MessageDispatcher
    private readonly SessionHandler? _sessionHandler;

    // Kiểm tra AccountStore trước khi chạy
    private readonly Func<bool> _accountStoreReady;

    // Danh sách Client đang kết nối
    private readonly ConcurrentDictionary<
        Guid,
        ClientRegistration> _clients = new();

    // TCP Listener
    private TcpListener? _listener;

    // Token dùng để dừng Server
    private CancellationTokenSource?
        _serverCancellation;

    // Task nhận Client
    private Task? _acceptLoopTask;

    // Task dừng Server
    private Task? _stopTask;

    // Trạng thái Server
    private int _state = (int)ServerState.Stopped;

    // Lưu trạng thái cũ/mới để báo event sau khi thoát lock
    private readonly record struct StateChange(
        ServerState OldState,
        ServerState NewState);

    public TcpServerService(
        ServerConfig config,
        SessionHandler? sessionHandler = null,
        Func<bool>? accountStoreReady = null,
        SessionManager? sessionManager = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        config.Validate();

        _config = config;
        _sessionHandler = sessionHandler;

        _accountStoreReady =
            accountStoreReady ?? (() => true);

        _sessionManager =
            sessionManager ?? new SessionManager();
    }

    // Lấy cấu hình Server
    public ServerConfig Config => _config;

    // Lấy SessionManager
    public SessionManager Sessions => _sessionManager;

    // Lấy trạng thái Server
    public ServerState State =>
        (ServerState)Volatile.Read(ref _state);

    // Kiểm tra Server có đang chạy không
    public bool IsRunning =>
        State == ServerState.Running;

    // Số Client đang kết nối
    public int ConnectedClientCount =>
        _clients.Count;

    // Các event cho GUI, Logger
    public event EventHandler<
        ServerStateChangedEventArgs>? StateChanged;

    public event EventHandler<
        ClientConnectionEventArgs>? ClientAccepted;

    public event EventHandler<
        ClientConnectionEventArgs>? ClientDisconnected;

    public event EventHandler<
        ClientRejectedEventArgs>? ClientRejected;

    public event EventHandler<
        ClientFaultedEventArgs>? ClientFaulted;

    public event EventHandler<
        ServerFaultedEventArgs>? AcceptLoopFaulted;

    // Khởi động Server
    public Task StartAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        StateChange? startingChange = null;
        StateChange? runningChange = null;
        StateChange? stoppedChange = null;

        try
        {
            lock (_lifecycleLock)
            {
                // Không cho khởi động hai lần
                if (State != ServerState.Stopped)
                {
                    throw new InvalidOperationException(
                        $"Server đang ở trạng thái {State}.");
                }

                // Kiểm tra cấu hình
                _config.Validate();

                // Kiểm tra AccountStore
                if (!_accountStoreReady())
                {
                    throw new InvalidOperationException(
                        "AccountStore chưa sẵn sàng.");
                }

                startingChange =
                    SetState(ServerState.Starting);

                TcpListener? listener = null;
                CancellationTokenSource?
                    serverCancellation = null;

                try
                {
                    // Tạo TCP Listener
                    listener = new TcpListener(
                        _config.GetBindAddress(),
                        _config.Port);

                    // Bắt đầu lắng nghe
                    listener.Start(
                        _config.MaxConnections);

                    serverCancellation =
                        new CancellationTokenSource();

                    _listener = listener;
                    _serverCancellation =
                        serverCancellation;

                    // Chạy vòng lặp nhận Client
                    _acceptLoopTask =
                        AcceptLoopAsync(
                            listener,
                            serverCancellation.Token);

                    runningChange =
                        SetState(ServerState.Running);
                }
                catch
                {
                    try
                    {
                        listener?.Stop();
                    }
                    finally
                    {
                        serverCancellation?.Dispose();

                        _listener = null;
                        _serverCancellation = null;
                        _acceptLoopTask = null;

                        stoppedChange =
                            SetState(ServerState.Stopped);
                    }

                    throw;
                }
            }
        }
        finally
        {
            // Báo event sau khi đã thoát lock
            RaiseStateChanged(startingChange);
            RaiseStateChanged(runningChange);
            RaiseStateChanged(stoppedChange);
        }

        return Task.CompletedTask;
    }

    // Dừng Server
    public Task StopAsync(
        CancellationToken cancellationToken = default)
    {
        Task stopTask;
        StateChange? stoppingChange = null;

        lock (_lifecycleLock)
        {
            if (State == ServerState.Stopped)
            {
                return Task.CompletedTask;
            }

            if (State == ServerState.Stopping
                && _stopTask is not null)
            {
                stopTask = _stopTask;
            }
            else
            {
                stoppingChange =
                    SetState(ServerState.Stopping);

                // Chạy nền để không giữ lock khi báo event
                stopTask = Task.Run(StopCoreAsync);

                _stopTask = stopTask;
            }
        }

        // Báo event ngoài lock
        RaiseStateChanged(stoppingChange);

        return WaitForStopAsync(
            stopTask,
            cancellationToken);
    }

    // Giải phóng Server
    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    // Vòng lặp nhận Client
    private async Task AcceptLoopAsync(
        TcpListener listener,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                client = await listener
                    .AcceptTcpClientAsync(
                        cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (ObjectDisposedException)
                when (cancellationToken.IsCancellationRequested
                    || State == ServerState.Stopping
                    || State == ServerState.Stopped)
            {
                break;
            }
            catch (SocketException)
                when (cancellationToken.IsCancellationRequested
                    || State == ServerState.Stopping
                    || State == ServerState.Stopped)
            {
                break;
            }
            catch (Exception exception)
            {
                RaiseAcceptLoopFaulted(exception);
                break;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                client.Dispose();
                break;
            }

            RegisterClient(
                client,
                cancellationToken);
        }
    }

    // Tạo phiên và đăng ký Client mới
    private void RegisterClient(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        Guid connectionId = Guid.NewGuid();

        IPEndPoint? remoteEndPoint =
            GetRemoteEndPoint(client);

        // Server đã đầy
        if (_clients.Count >= _config.MaxConnections)
        {
            // Gửi SERVER_FULL ở task riêng
            // để không chặn AcceptLoop
            _ = Task.Run(
                () => RejectForCapacityAsync(
                    client,
                    connectionId,
                    remoteEndPoint,
                    cancellationToken));

            return;
        }

        ClientSession session;

        try
        {
            // Tạo phiên mới
            session = new ClientSession(
                connectionId,
                client);
        }
        catch (Exception exception)
        {
            client.Dispose();

            RaiseClientFaulted(
                new ClientFaultedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    exception));

            return;
        }

        // Đăng ký phiên vào SessionManager
        if (!_sessionManager.Register(session))
        {
            session.Close();

            RaiseClientRejected(
                new ClientRejectedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    "Không thể đăng ký phiên."));

            return;
        }

        var registration =
            new ClientRegistration(session);

        if (!_clients.TryAdd(
                connectionId,
                registration))
        {
            _sessionManager.Remove(
                connectionId,
                out _);

            RaiseClientRejected(
                new ClientRejectedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    "Không thể thêm Client vào Server."));

            return;
        }

        RaiseClientAccepted(
            registration.ToEventArgs());

        // Mỗi phiên chạy riêng
        registration.HandlerTask =
            Task.Run(
                () => RunSessionAsync(
                    registration,
                    cancellationToken));
    }

    // Gửi lỗi SERVER_FULL khi Server đầy
    private async Task RejectForCapacityAsync(
        TcpClient client,
        Guid connectionId,
        IPEndPoint? remoteEndPoint,
        CancellationToken cancellationToken)
    {
        try
        {
            Packet errorPacket =
                PacketSerializer.CreatePacket(
                    MessageType.Error,
                    new ErrorPayload
                    {
                        Code = ErrorCodes.ServerFull,
                        Message =
                            "Server đã đủ số lượng Client."
                    });

            NetworkStream stream = client.GetStream();

            // Best-effort, gửi tối đa 1 giây
            await FrameCodec.WritePacketAsync(
                stream,
                errorPacket,
                TimeSpan.FromSeconds(1),
                cancellationToken);
        }
        catch
        {
            // Client có thể đã ngắt kết nối
        }
        finally
        {
            try
            {
                client.Dispose();
            }
            catch
            {
                // Bỏ qua
            }

            RaiseClientRejected(
                new ClientRejectedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    "Server đã đủ số lượng Client."));
        }
    }

    // Xử lý một phiên
    private async Task RunSessionAsync(
        ClientRegistration registration,
        CancellationToken cancellationToken)
    {
        ClientSession session = registration.Session;

        try
        {
            if (_sessionHandler is null)
            {
                // SV-02 chưa có dispatcher,
                // giữ phiên đến khi Server dừng
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
            }
            else
            {
                await _sessionHandler(
                    session,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Bình thường khi Server dừng
        }
        catch (Exception exception)
        {
            RaiseClientFaulted(
                new ClientFaultedEventArgs(
                    session.ConnectionId,
                    session.RemoteEndPoint,
                    exception));
        }
        finally
        {
            RemoveClient(registration);
        }
    }

    // Dừng Listener và đóng phiên
    private async Task StopCoreAsync()
    {
        TcpListener? listener;
        CancellationTokenSource? serverCancellation;
        Task? acceptLoopTask;

        lock (_lifecycleLock)
        {
            listener = _listener;
            serverCancellation = _serverCancellation;
            acceptLoopTask = _acceptLoopTask;
        }

        // Hủy vòng lặp nhận Client
        try
        {
            serverCancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Đã giải phóng
        }

        // Dừng Listener
        try
        {
            listener?.Stop();
        }
        catch (ObjectDisposedException)
        {
            // Đã dừng
        }

        // Chờ AcceptLoop dừng xong rồi mới lấy danh sách
        if (acceptLoopTask is not null)
        {
            try
            {
                await acceptLoopTask;
            }
            catch
            {
                // Lỗi đã báo qua event
            }
        }

        ClientRegistration[] registrations =
            _clients.Values.ToArray();

        // Đóng tất cả phiên
        foreach (ClientRegistration registration
                 in registrations)
        {
            try
            {
                registration.Session.Close();
            }
            catch (Exception exception)
            {
                RaiseClientFaulted(
                    new ClientFaultedEventArgs(
                        registration.ConnectionId,
                        registration.Session.RemoteEndPoint,
                        exception));
            }
        }

        try
        {
            Task[] handlerTasks =
                registrations
                    .Select(
                        registration =>
                            registration.HandlerTask)
                    .Where(
                        task =>
                            task is not null)
                    .Cast<Task>()
                    .ToArray();

            if (handlerTasks.Length > 0)
            {
                try
                {
                    // Chờ tối đa 5 giây
                    await Task.WhenAll(handlerTasks)
                        .WaitAsync(
                            TimeSpan.FromSeconds(5));
                }
                catch (TimeoutException)
                {
                    // Hết giờ vẫn tiếp tục dọn dẹp
                }
            }
        }
        finally
        {
            foreach (ClientRegistration registration
                     in registrations)
            {
                RemoveClient(registration);
            }

            StateChange? stoppedChange;

            lock (_lifecycleLock)
            {
                _listener = null;
                _acceptLoopTask = null;

                _serverCancellation?.Dispose();
                _serverCancellation = null;

                _stopTask = null;

                stoppedChange =
                    SetState(ServerState.Stopped);
            }

            // Báo event ngoài lock
            RaiseStateChanged(stoppedChange);
        }
    }

    // Xóa Client khỏi danh sách và SessionManager
    private void RemoveClient(
        ClientRegistration registration)
    {
        if (!_clients.TryRemove(
                registration.ConnectionId,
                out _))
        {
            return;
        }

        try
        {
            _sessionManager.Remove(
                registration.ConnectionId,
                out _);
        }
        finally
        {
            RaiseClientDisconnected(
                registration.ToEventArgs());
        }
    }

    // Đổi trạng thái Server
    private StateChange? SetState(
        ServerState newState)
    {
        ServerState oldState =
            (ServerState)Volatile.Read(ref _state);

        if (oldState == newState)
        {
            return null;
        }

        Volatile.Write(
            ref _state,
            (int)newState);

        return new StateChange(
            oldState,
            newState);
    }

    // Báo event StateChanged, luôn gọi ngoài lock
    private void RaiseStateChanged(
        StateChange? change)
    {
        if (change is null)
        {
            return;
        }

        try
        {
            StateChanged?.Invoke(
                this,
                new ServerStateChangedEventArgs(
                    change.Value.OldState,
                    change.Value.NewState));
        }
        catch
        {
            // Không để lỗi event làm hỏng Server
        }
    }

    // Lấy địa chỉ Client
    private static IPEndPoint?
        GetRemoteEndPoint(TcpClient client)
    {
        try
        {
            return client.Client.RemoteEndPoint
                as IPEndPoint;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }

    // Event Client kết nối
    private void RaiseClientAccepted(
        ClientConnectionEventArgs args)
    {
        try
        {
            ClientAccepted?.Invoke(this, args);
        }
        catch
        {
            // Bỏ qua
        }
    }

    // Event Client ngắt kết nối
    private void RaiseClientDisconnected(
        ClientConnectionEventArgs args)
    {
        try
        {
            ClientDisconnected?.Invoke(this, args);
        }
        catch
        {
            // Bỏ qua
        }
    }

    // Event Server đầy
    private void RaiseClientRejected(
        ClientRejectedEventArgs args)
    {
        try
        {
            ClientRejected?.Invoke(this, args);
        }
        catch
        {
            // Bỏ qua
        }
    }

    // Event Client bị lỗi
    private void RaiseClientFaulted(
        ClientFaultedEventArgs args)
    {
        try
        {
            ClientFaulted?.Invoke(this, args);
        }
        catch
        {
            // Bỏ qua
        }
    }

    // Event vòng lặp bị lỗi
    private void RaiseAcceptLoopFaulted(
        Exception exception)
    {
        try
        {
            AcceptLoopFaulted?.Invoke(
                this,
                new ServerFaultedEventArgs(
                    exception));
        }
        catch
        {
            // Bỏ qua
        }
    }

    // Chờ Server dừng xong
    private static async Task WaitForStopAsync(
        Task stopTask,
        CancellationToken cancellationToken)
    {
        await stopTask.WaitAsync(
            cancellationToken);
    }

    // Thông tin một Client
    private sealed class ClientRegistration
    {
        public ClientRegistration(
            ClientSession session)
        {
            Session = session;
        }

        public ClientSession Session { get; }

        public Guid ConnectionId =>
            Session.ConnectionId;

        public Task? HandlerTask { get; set; }

        public ClientConnectionEventArgs ToEventArgs()
        {
            return new ClientConnectionEventArgs(
                ConnectionId,
                Session.TcpClient,
                Session.RemoteEndPoint);
        }
    }
}

// Hàm xử lý phiên, SV-03 truyền MessageDispatcher vào
public delegate Task SessionHandler(
    ClientSession session,
    CancellationToken cancellationToken);

// Event Client kết nối
public sealed class ClientConnectionEventArgs : EventArgs
{
    public ClientConnectionEventArgs(
        Guid connectionId,
        TcpClient client,
        IPEndPoint? remoteEndPoint)
    {
        ConnectionId = connectionId;
        Client = client;
        RemoteEndPoint = remoteEndPoint;
    }

    public Guid ConnectionId { get; }

    public TcpClient Client { get; }

    public IPEndPoint? RemoteEndPoint { get; }
}

// Event Client bị từ chối
public sealed class ClientRejectedEventArgs : EventArgs
{
    public ClientRejectedEventArgs(
        Guid connectionId,
        IPEndPoint? remoteEndPoint,
        string reason)
    {
        ConnectionId = connectionId;
        RemoteEndPoint = remoteEndPoint;
        Reason = reason;
    }

    public Guid ConnectionId { get; }

    public IPEndPoint? RemoteEndPoint { get; }

    public string Reason { get; }
}

// Event Client bị lỗi
public sealed class ClientFaultedEventArgs : EventArgs
{
    public ClientFaultedEventArgs(
        Guid connectionId,
        IPEndPoint? remoteEndPoint,
        Exception exception)
    {
        ConnectionId = connectionId;
        RemoteEndPoint = remoteEndPoint;
        Exception = exception;
    }

    public Guid ConnectionId { get; }

    public IPEndPoint? RemoteEndPoint { get; }

    public Exception Exception { get; }
}

// Event Server bị lỗi
public sealed class ServerFaultedEventArgs : EventArgs
{
    public ServerFaultedEventArgs(
        Exception exception)
    {
        Exception = exception;
    }

    public Exception Exception { get; }
}

// Event trạng thái Server thay đổi
public sealed class ServerStateChangedEventArgs : EventArgs
{
    public ServerStateChangedEventArgs(
        ServerState oldState,
        ServerState newState)
    {
        OldState = oldState;
        NewState = newState;
    }

    public ServerState OldState { get; }

    public ServerState NewState { get; }
}