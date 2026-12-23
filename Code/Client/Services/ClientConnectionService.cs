using System.Net.Sockets;
using Chat.Client.Networking;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed class ClientConnectionService : IAsyncDisposable
{
    private readonly ReceiveDispatcher _dispatcher;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private CancellationTokenSource? _sessionCts;
    private Task? _receiveTask;
    private int _isCleaningUp;

    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;

    public event Action<ConnectionState>? StateChanged;
    public event Action<string>? Disconnected;
    public event Action<Exception>? ProtocolError;

    public ClientConnectionService(ReceiveDispatcher dispatcher)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    private void SetState(ConnectionState newState)
    {
        State = newState;
        StateChanged?.Invoke(newState);
    }

    public async Task ConnectAndLoginAsync(
        ClientConfig config,
        string username,
        string password,
        CancellationToken externalToken = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (State != ConnectionState.Disconnected)
        {
            throw new InvalidOperationException("Client đang có phiên kết nối hoặc đang kết nối.");
        }

        config.Validate();
        _dispatcher.ResetSession();
        Interlocked.Exchange(ref _isCleaningUp, 0);

        _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        SetState(ConnectionState.Connecting);

        try
        {
            var ipAddress = await config.ResolveIpv4Async(_sessionCts.Token);

            _tcpClient = new TcpClient(AddressFamily.InterNetwork);
            using (var connectCts = CancellationTokenSource.CreateLinkedTokenSource(_sessionCts.Token))
            {
                connectCts.CancelAfter(ProtocolConstants.ConnectTimeout);
                await _tcpClient.ConnectAsync(ipAddress, config.ServerPort, connectCts.Token);
            }

            _stream = _tcpClient.GetStream();
            _receiveTask = Task.Run(() => ReceiveLoopAsync(_stream, _sessionCts.Token));

            SetState(ConnectionState.Authenticating);

            var loginPacket = PacketSerializer.CreatePacket(
                MessageType.LoginRequest,
                new LoginRequest
                {
                    Username = username,
                    Password = password
                },
                Guid.NewGuid());

            using var loginCts = CancellationTokenSource.CreateLinkedTokenSource(_sessionCts.Token);
            loginCts.CancelAfter(ProtocolConstants.LoginTimeout);
            await SendPacketAsync(loginPacket, loginCts.Token);
        }
        catch
        {
            await CleanupAsync("Kết nối hoặc gửi yêu cầu đăng nhập thất bại.");
            throw;
        }
    }

    public Task SendProfileSetupAsync(
        string displayName,
        int avatarId,
        CancellationToken cancellationToken = default)
    {
        var packet = PacketSerializer.CreatePacket(
            MessageType.ProfileSetupRequest,
            new ProfileSetupRequest
            {
                DisplayName = displayName,
                AvatarId = avatarId
            },
            Guid.NewGuid());

        return SendPacketAsync(packet, cancellationToken);
    }

    public void MarkProfileSetupRequired()
    {
        SetState(ConnectionState.SettingUpProfile);
    }

    public void MarkConnected()
    {
        SetState(ConnectionState.Connected);
    }

    public async Task SendPacketAsync(
        Packet packet,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(packet);

        NetworkStream? stream = _stream;
        if (stream is null)
        {
            throw new InvalidOperationException("Chưa kết nối tới Server.");
        }

        byte[] frame = FrameCodec.EncodePacket(packet);

        using var lockCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lockCts.CancelAfter(ProtocolConstants.SendLockTimeout);

        bool acquired = false;
        try
        {
            await _sendLock.WaitAsync(lockCts.Token);
            acquired = true;

            using var writeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            writeCts.CancelAfter(ProtocolConstants.WriteTimeout);

            await stream.WriteAsync(frame, writeCts.Token);
            await stream.FlushAsync(writeCts.Token);
        }
        finally
        {
            if (acquired)
            {
                _sendLock.Release();
            }
        }
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                byte[] payload = await FrameCodec.ReadFramePayloadAsync(stream, cancellationToken);
                if (payload.Length == 0)
                {
                    await CleanupAsync("Server đã đóng kết nối (EOF).");
                    return;
                }

                Packet packet = PacketSerializer.Deserialize(payload);
                _dispatcher.Dispatch(packet);
            }
        }
        catch (OperationCanceledException)
        {
            // Hủy chủ động khi Disconnect/Cleanup
        }
        catch (Exception ex)
        {
            ProtocolError?.Invoke(ex);
            await CleanupAsync($"Mất kết nối: {ex.Message}");
        }
    }

    public async Task DisconnectAsync()
    {
        if (State == ConnectionState.Disconnected || State == ConnectionState.Disconnecting)
        {
            return;
        }

        SetState(ConnectionState.Disconnecting);

        try
        {
            if (_stream is not null)
            {
                var disconnectPacket = PacketSerializer.CreatePacket(
                    MessageType.Disconnect,
                    new DisconnectPayload());
                await SendPacketAsync(disconnectPacket);
            }
        }
        catch
        {
            // Bỏ qua lỗi khi cố gắng gửi DISCONNECT lúc ngắt kết nối
        }
        finally
        {
            await CleanupAsync("Đã ngắt kết nối.");
        }
    }

    private async Task CleanupAsync(string reason)
    {
        if (Interlocked.Exchange(ref _isCleaningUp, 1) == 1)
        {
            return;
        }

        _sessionCts?.Cancel();

        try { _stream?.Dispose(); } catch { }
        try { _tcpClient?.Dispose(); } catch { }

        if (_receiveTask is not null)
        {
            try
            {
                await _receiveTask.WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // Không chờ vô hạn
            }
        }

        _stream = null;
        _tcpClient = null;
        _receiveTask = null;
        _sessionCts?.Dispose();
        _sessionCts = null;

        SetState(ConnectionState.Disconnected);
        Disconnected?.Invoke(reason);
    }

    public async ValueTask DisposeAsync()
    {
        await CleanupAsync("Giải phóng tài nguyên ClientConnectionService.");
        _sendLock.Dispose();
    }
}