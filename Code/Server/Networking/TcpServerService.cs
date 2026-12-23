using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Chat.Server.Configuration;
using Chat.Server.State;

namespace Chat.Server.Networking;

public sealed class TcpServerService : IAsyncDisposable
{
    // tránh start và stop cùng lúc
    private readonly object _lifecycleLock = new();

    // cấu hình server
    private readonly ServerConfig _config;

    // xử lý client
    private readonly ClientHandler? _clientHandler;

    // kiểm tra tài khoản trước khi chạy server
    private readonly Func<bool> _accountStoreReady;

    // danh sách client đang kết nối
    private readonly ConcurrentDictionary<
        Guid,
        ClientRegistration> _clients = new();

    // server lắng nghe kết nối
    private TcpListener? _listener;

    // dùng để dừng server
    private CancellationTokenSource?
        _serverCancellation;

    // vòng lặp nhận client
    private Task? _acceptLoopTask;

    // tác vụ dừng server
    private Task? _stopTask;

    // trạng thái server
    private int _state = (int)ServerState.Stopped;

    public TcpServerService(
        ServerConfig config,
        ClientHandler? clientHandler = null,
        Func<bool>? accountStoreReady = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        config.Validate();

        _config = config;
        _clientHandler = clientHandler;

        _accountStoreReady =
    accountStoreReady ?? (() => true);
    }

    // lấy cấu hình server
    public ServerConfig Config => _config;

    // lấy trạng thái server
    public ServerState State =>
        (ServerState)Volatile.Read(ref _state);

    // kiểm tra server có đang chạy không
    public bool IsRunning =>
        State == ServerState.Running;

    // đếm số client đang kết nối
    public int ConnectedClientCount =>
        _clients.Count;

    // các sự kiện thông báo cho giao diện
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

    // khởi động server
    public Task StartAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lifecycleLock)
        {
            // kiểm tra server đã chạy chưa
            if (State != ServerState.Stopped)
            {
                throw new InvalidOperationException(
                    $"Server đang ở trạng thái {State}.");
            }

            // kiểm tra cấu hình
            _config.Validate();

            // kiểm tra tài khoản
            if (!_accountStoreReady())
            {
                throw new InvalidOperationException(
                    "AccountStore chưa sẵn sàng.");
            }

            SetState(ServerState.Starting);

            TcpListener? listener = null;

            CancellationTokenSource?
                serverCancellation = null;

            try
            {
                // tạo server
                listener = new TcpListener(
                    _config.GetBindAddress(),
                    _config.Port);

                // bắt đầu nhận kết nối
                listener.Start(_config.MaxConnections);

                serverCancellation =
                    new CancellationTokenSource();

                _listener = listener;

                _serverCancellation =
                    serverCancellation;

                // chạy vòng lặp nhận client
                _acceptLoopTask =
                    AcceptLoopAsync(
                        listener,
                        serverCancellation.Token);

                SetState(ServerState.Running);
            }
            catch
            {
                // nếu có lỗi thì dọn dẹp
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

                    SetState(ServerState.Stopped);
                }

                throw;
            }
        }

        return Task.CompletedTask;
    }

    // dừng server
    public Task StopAsync(
        CancellationToken cancellationToken = default)
    {
        Task stopTask;

        lock (_lifecycleLock)
        {
            // nếu server đã dừng thì bỏ qua
            if (State == ServerState.Stopped)
            {
                return Task.CompletedTask;
            }

            // nếu đang dừng thì chờ tác vụ hiện tại
            if (State == ServerState.Stopping
                && _stopTask is not null)
            {
                stopTask = _stopTask;
            }
            else
            {
                SetState(ServerState.Stopping);

                stopTask = StopCoreAsync();

                _stopTask = stopTask;
            }
        }

        return WaitForStopAsync(
            stopTask,
            cancellationToken);
    }

    // giải phóng tài nguyên server
    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    // vòng lặp chờ client kết nối
    private async Task AcceptLoopAsync(
        TcpListener listener,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;

            try
            {
                // chờ client kết nối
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

            // nếu server đang dừng thì đóng client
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

    // thêm client vào danh sách
    private void RegisterClient(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        Guid connectionId = Guid.NewGuid();

        IPEndPoint? remoteEndPoint =
            GetRemoteEndPoint(client);

        // kiểm tra số lượng client
        if (_clients.Count >= _config.MaxConnections)
        {
            client.Dispose();

            RaiseClientRejected(
                new ClientRejectedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    "Server đã đủ số lượng Client."));

            return;
        }

        var registration =
            new ClientRegistration(
                connectionId,
                client,
                remoteEndPoint);

        // lưu client vào danh sách
        if (!_clients.TryAdd(
                connectionId,
                registration))
        {
            client.Dispose();

            RaiseClientRejected(
                new ClientRejectedEventArgs(
                    connectionId,
                    remoteEndPoint,
                    "Không thể thêm Client vào Server."));

            return;
        }

        // báo khi có client mới
        RaiseClientAccepted(
            registration.ToEventArgs());

        // xử lý từng client riêng
        registration.HandlerTask =
            Task.Run(
                () => RunClientAsync(
                    registration,
                    cancellationToken));
    }

    // xử lý client
    private async Task RunClientAsync(
        ClientRegistration registration,
        CancellationToken cancellationToken)
    {
        try
        {
            if (_clientHandler is null)
            {
                // giữ kết nối khi chưa có hàm xử lý
                // phần xử lý phiên đăng nhập sẽ làm sau
                await Task.Delay(
                    Timeout.InfiniteTimeSpan,
                    cancellationToken);
            }
            else
            {
                // gọi hàm xử lý client
                await _clientHandler(
                    registration.Client,
                    registration.ConnectionId,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // trường hợp bình thường khi dừng server
        }
        catch (Exception exception)
        {
            RaiseClientFaulted(
                new ClientFaultedEventArgs(
                    registration.ConnectionId,
                    registration.RemoteEndPoint,
                    exception));
        }
        finally
        {
            // xóa client sau khi kết thúc
            RemoveClient(registration);
        }
    }

    // dừng server và đóng các client
    private async Task StopCoreAsync()
    {
        TcpListener? listener;
        CancellationTokenSource?
            serverCancellation;
        Task? acceptLoopTask;
        ClientRegistration[] registrations;

        lock (_lifecycleLock)
        {
            listener = _listener;

            serverCancellation =
                _serverCancellation;

            acceptLoopTask =
                _acceptLoopTask;

            registrations =
                _clients.Values.ToArray();
        }

        // dừng vòng lặp nhận client
        try
        {
            serverCancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // token đã được giải phóng
        }

        // dừng server lắng nghe
        try
        {
            listener?.Stop();
        }
        catch (ObjectDisposedException)
        {
            // server đã được dừng trước đó
        }

        // đóng các client đang kết nối
        foreach (ClientRegistration registration
                 in registrations)
        {
            try
            {
                registration.Client.Dispose();
            }
            catch (Exception exception)
            {
                RaiseClientFaulted(
                    new ClientFaultedEventArgs(
                        registration.ConnectionId,
                        registration.RemoteEndPoint,
                        exception));
            }
        }

        try
        {
            // chờ vòng lặp nhận client kết thúc
            if (acceptLoopTask is not null)
            {
                await acceptLoopTask;
            }

            // chờ các client xử lý xong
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
                await Task.WhenAll(handlerTasks);
            }
        }
        finally
        {
            // xóa các client còn lại
            foreach (ClientRegistration registration
                     in registrations)
            {
                RemoveClient(registration);
            }

            lock (_lifecycleLock)
            {
                _listener = null;
                _acceptLoopTask = null;

                _serverCancellation?.Dispose();
                _serverCancellation = null;

                _stopTask = null;

                SetState(ServerState.Stopped);
            }
        }
    }

    // xóa client khỏi danh sách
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
            registration.Client.Dispose();
        }
        finally
        {
            RaiseClientDisconnected(
                registration.ToEventArgs());
        }
    }

    // cập nhật trạng thái server
    private void SetState(ServerState newState)
    {
        ServerState oldState =
            (ServerState)Volatile.Read(ref _state);

        if (oldState == newState)
        {
            return;
        }

        Volatile.Write(
            ref _state,
            (int)newState);

        try
        {
            StateChanged?.Invoke(
                this,
                new ServerStateChangedEventArgs(
                    oldState,
                    newState));
        }
        catch
        {
            // bỏ qua lỗi từ sự kiện
        }
    }

    // lấy địa chỉ client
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

    // báo khi có client kết nối
    private void RaiseClientAccepted(
        ClientConnectionEventArgs args)
    {
        try
        {
            ClientAccepted?.Invoke(this, args);
        }
        catch
        {
            // bỏ qua lỗi sự kiện
        }
    }

    // báo khi client ngắt kết nối
    private void RaiseClientDisconnected(
        ClientConnectionEventArgs args)
    {
        try
        {
            ClientDisconnected?.Invoke(this, args);
        }
        catch
        {
            // bỏ qua lỗi sự kiện
        }
    }

    // báo khi server từ chối client
    private void RaiseClientRejected(
        ClientRejectedEventArgs args)
    {
        try
        {
            ClientRejected?.Invoke(this, args);
        }
        catch
        {
            // bỏ qua lỗi sự kiện
        }
    }

    // báo khi client gặp lỗi
    private void RaiseClientFaulted(
        ClientFaultedEventArgs args)
    {
        try
        {
            ClientFaulted?.Invoke(this, args);
        }
        catch
        {
            // bỏ qua lỗi sự kiện
        }
    }

    // báo khi server gặp lỗi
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
            // bỏ qua lỗi sự kiện
        }
    }

    // chờ server dừng xong
    private static async Task WaitForStopAsync(
        Task stopTask,
        CancellationToken cancellationToken)
    {
        await stopTask.WaitAsync(
            cancellationToken);
    }

    // lưu thông tin client
    private sealed class ClientRegistration
    {
        public ClientRegistration(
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

        public Task? HandlerTask { get; set; }

        public ClientConnectionEventArgs ToEventArgs()
        {
            return new ClientConnectionEventArgs(
                ConnectionId,
                Client,
                RemoteEndPoint);
        }
    }
}

// hàm xử lý client
public delegate Task ClientHandler(
    TcpClient client,
    Guid connectionId,
    CancellationToken cancellationToken);

// thông tin client khi kết nối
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

// thông tin client bị từ chối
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

// thông tin lỗi của client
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

// thông tin lỗi của server
public sealed class ServerFaultedEventArgs : EventArgs
{
    public ServerFaultedEventArgs(
        Exception exception)
    {
        Exception = exception;
    }

    public Exception Exception { get; }
}

// thông tin khi trạng thái server thay đổi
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