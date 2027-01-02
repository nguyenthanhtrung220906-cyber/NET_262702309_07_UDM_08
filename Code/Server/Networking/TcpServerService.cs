using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Chat.Server.Configuration;
using Chat.Server.Handlers;
using Chat.Server.Sessions;
using Chat.Server.State;
using Chat.Server.Storage;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Server.Networking;

public sealed class TcpServerService : IAsyncDisposable
{
    private readonly object _lifecycleLock = new();

    private readonly ServerConfig _config;

    private readonly SessionManager _sessionManager;

    private readonly MessageStore _messageStore;

    private readonly ChatHandler _chatHandler;

    private readonly MessageDispatcher _dispatcher;

    private readonly SessionHandler? _sessionHandler;

    private readonly Func<bool> _accountStoreReady;

    private readonly ConcurrentDictionary<
        Guid,
        ClientRegistration> _clients = new();

    private TcpListener? _listener;

    private CancellationTokenSource?
        _serverCancellation;

    private Task? _acceptLoopTask;

    private Task? _stopTask;

    private int _state = (int)ServerState.Stopped;

    private readonly record struct StateChange(
        ServerState OldState,
        ServerState NewState);

    public TcpServerService(
        ServerConfig config,
        SessionHandler? sessionHandler = null,
        Func<bool>? accountStoreReady = null,
        SessionManager? sessionManager = null,
        MessageDispatcher? dispatcher = null,
        MessageStore? messageStore = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        config.Validate();

        _config = config;
        _sessionHandler = sessionHandler;

        _accountStoreReady =
            accountStoreReady ?? (() => true);

        _messageStore =
            messageStore ?? new MessageStore();

        _sessionManager =
            sessionManager
            ?? dispatcher?.SessionManager
            ?? new SessionManager();

        _chatHandler = new ChatHandler(
            _sessionManager,
            _messageStore);

        _dispatcher =
            dispatcher
            ?? new MessageDispatcher(_sessionManager);

        if (!_dispatcher.HasHandler(MessageType.ChatSend))
        {
            _dispatcher.RegisterHandler(
                MessageType.ChatSend,
                _chatHandler.HandleAsync);
        }
    }

    public ServerConfig Config => _config;

    public SessionManager Sessions => _sessionManager;

    public MessageStore Messages => _messageStore;

    public ChatHandler ChatHandler => _chatHandler;

    public MessageDispatcher Dispatcher => _dispatcher;

    public ServerState State =>
        (ServerState)Volatile.Read(ref _state);

    public bool IsRunning =>
        State == ServerState.Running;

    public int ConnectedClientCount =>
        _clients.Count;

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
                if (State != ServerState.Stopped)
                {
                    throw new InvalidOperationException(
                        $"Server đang ở trạng thái {State}.");
                }

                _config.Validate();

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
                    listener = new TcpListener(
                        _config.GetBindAddress(),
                        _config.Port);

                    listener.Start(
                        _config.MaxConnections);

                    // Kho tin và Sequence bắt đầu lại
                    // mỗi lần Server chạy
                    _messageStore.Reset();

                    serverCancellation =
                        new CancellationTokenSource();

                    _listener = listener;
                    _serverCancellation =
                        serverCancellation;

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
            RaiseStateChanged(startingChange);
            RaiseStateChanged(runningChange);
            RaiseStateChanged(stoppedChange);
        }

        return Task.CompletedTask;
    }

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

                stopTask = Task.Run(StopCoreAsync);

                _stopTask = stopTask;
            }
        }

        RaiseStateChanged(stoppingChange);

        return WaitForStopAsync(
            stopTask,
            cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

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

    private void RegisterClient(
        TcpClient client,
        CancellationToken cancellationToken)
    {
        Guid connectionId = Guid.NewGuid();

        IPEndPoint? remoteEndPoint =
            GetRemoteEndPoint(client);

        if (_clients.Count >= _config.MaxConnections)
        {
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

        registration.HandlerTask =
            Task.Run(
                () => RunSessionAsync(
                    registration,
                    cancellationToken));
    }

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

    private async Task RunSessionAsync(
        ClientRegistration registration,
        CancellationToken cancellationToken)
    {
        ClientSession session = registration.Session;

        try
        {
            if (_sessionHandler is not null)
            {
                await _sessionHandler(
                    session,
                    cancellationToken);
            }
            else
            {
                await RunSessionLoopAsync(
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
            // Luôn dọn đúng phiên này khi EOF/lỗi/disconnect
            RemoveClient(registration);
        }
    }

    // Đọc packet; EOF/lỗi socket chỉ kết thúc phiên này
    private async Task RunSessionLoopAsync(
        ClientSession session,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested
            && !session.IsClosed)
        {
            byte[]? payload;

            try
            {
                payload = await FrameCodec.ReadFrameAsync(
                    session.NetworkStream,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (EndOfStreamException)
            {
                break;
            }
            catch (TimeoutException)
            {
                break;
            }
            catch (IOException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }

            if (payload is null)
            {
                break;
            }

            Packet? packet;

            try
            {
                packet = PacketSerializer.Deserialize(
                    payload);
            }
            catch (NotSupportedException exception)
            {
                bool unsupportedVersion =
                    exception.Message
                        == ErrorCodes.UnsupportedVersion;

                string code =
                    unsupportedVersion
                        ? ErrorCodes.UnsupportedVersion
                        : ErrorCodes.UnsupportedType;

                await MessageDispatcher.SendErrorAsync(
                    session,
                    code,
                    "Packet không được hỗ trợ.",
                    TryGetRequestId(payload),
                    cancellationToken);

                if (unsupportedVersion)
                {
                    break;
                }

                continue;
            }
            catch (JsonException)
            {
                await MessageDispatcher.SendErrorAsync(
                    session,
                    ErrorCodes.InvalidRequest,
                    "Packet không hợp lệ.",
                    TryGetRequestId(payload),
                    cancellationToken);

                continue;
            }

            bool continueSession;

            try
            {
                continueSession =
                    await _dispatcher.DispatchAsync(
                        session,
                        packet,
                        cancellationToken);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            if (!continueSession)
            {
                break;
            }
        }
    }

    private static Guid? TryGetRequestId(
        byte[] payload)
    {
        return PacketSerializer.TryExtractRequestId(
            payload,
            out Guid requestId)
            ? requestId
            : null;
    }

    // Gửi SERVER_SHUTDOWN tới một phiên
    private static async Task NotifyShutdownAsync(
        ClientSession session,
        Packet shutdownPacket)
    {
        try
        {
            await session.SendPacketAsync(
                shutdownPacket,
                CancellationToken.None);
        }
        catch
        {
            // Client có thể đã ngắt kết nối
        }
    }

    // Dừng Server: ngừng nhận Client mới,
    // báo SERVER_SHUTDOWN, sau đó hủy và dọn phiên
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

        // Ngừng nhận Client mới trước
        try
        {
            listener?.Stop();
        }
        catch (ObjectDisposedException)
        {
            // Listener đã dừng
        }

        // Chờ vòng nhận kết nối kết thúc
        if (acceptLoopTask is not null)
        {
            try
            {
                await acceptLoopTask;
            }
            catch
            {
                // Vẫn tiếp tục cleanup
            }
        }

        ClientRegistration[] registrations =
            _clients.Values.ToArray();

        // Gửi SERVER_SHUTDOWN trước khi hủy vòng đọc
        if (registrations.Length > 0)
        {
            Packet shutdownPacket =
                PacketSerializer.CreatePacket(
                    MessageType.ServerShutdown,
                    new ServerShutdownPayload
                    {
                        Reason = "Server đang tắt."
                    });

            Task[] notifyTasks =
                registrations
                    .Select(registration =>
                        NotifyShutdownAsync(
                            registration.Session,
                            shutdownPacket))
                    .ToArray();

            try
            {
                await Task.WhenAll(notifyTasks)
                    .WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch
            {
                // Một Client lỗi hoặc quá thời gian
                // vẫn tiếp tục tắt Server
            }
        }

        // Sau khi báo shutdown mới hủy các tác vụ phiên
        try
        {
            serverCancellation?.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Token đã được giải phóng
        }

        // Đóng từng phiên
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
                    .Select(registration =>
                        registration.HandlerTask)
                    .Where(task => task is not null)
                    .Cast<Task>()
                    .ToArray();

            if (handlerTasks.Length > 0)
            {
                try
                {
                    await Task.WhenAll(handlerTasks)
                        .WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (TimeoutException)
                {
                    // Hết giờ vẫn tiếp tục dọn dẹp
                }
            }
        }
        finally
        {
            // Dọn lần cuối; RemoveClient an toàn khi gọi lặp
            foreach (ClientRegistration registration
                     in registrations)
            {
                try
                {
                    RemoveClient(registration);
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

            RaiseStateChanged(stoppedChange);
        }
    }

    // Xóa đúng phiên khỏi danh sách và SessionManager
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

    private static async Task WaitForStopAsync(
        Task stopTask,
        CancellationToken cancellationToken)
    {
        await stopTask.WaitAsync(
            cancellationToken);
    }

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

public delegate Task SessionHandler(
    ClientSession session,
    CancellationToken cancellationToken);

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

public sealed class ServerFaultedEventArgs : EventArgs
{
    public ServerFaultedEventArgs(
        Exception exception)
    {
        Exception = exception;
    }

    public Exception Exception { get; }
}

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