using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text.Json;
using Chat.Client.Configuration;
using Chat.Client.State;
using Chat.Shared.Protocol;

namespace Chat.Client.Networking;

public sealed class ClientConnectionService : IAsyncDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly ReceiveDispatcher _dispatcher = new();
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<Packet>> _pendingAuthRequests = new();

    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveLoopTask;
    private bool _disposed;

    public ClientConnectionService()
    {
        _dispatcher.AuthPacketReceived += OnAuthResponseReceived;
        _dispatcher.ErrorReceived += OnAuthResponseReceived;
    }

    public ReceiveDispatcher Dispatcher => _dispatcher;
    public ConnectionState State { get; private set; } = ConnectionState.Disconnected;
    public bool IsConnected => !_disposed && _client?.Connected == true && _stream is not null;

    public event Action<ConnectionState>? StateChanged;
    public event Action<Exception>? TransportFaulted;
    public event Action? Disconnected;

    public async Task ConnectAsync(ClientConfig config, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        if (IsConnected)
            return;

        SetState(ConnectionState.Connecting);

        var endpoint = await config.ToIPEndPointAsync(cancellationToken).ConfigureAwait(false);
        var client = new TcpClient(AddressFamily.InterNetwork)
        {
            NoDelay = true
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(config.ConnectTimeoutMs);

        try
        {
            await client.ConnectAsync(endpoint.Address, endpoint.Port, timeoutCts.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            SetState(ConnectionState.Disconnected);
            throw;
        }

        _client = client;
        _stream = client.GetStream();
        _receiveCts = new CancellationTokenSource();
        _receiveLoopTask = Task.Run(() => ReceiveLoopAsync(_stream, _receiveCts.Token), CancellationToken.None);
    }

    public async Task SendPacketAsync(Packet packet, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(packet);

        NetworkStream stream = _stream ?? throw new InvalidOperationException("Client is not connected.");
        if (!IsConnected)
            throw new InvalidOperationException("Client is not connected.");

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await FrameCodec.WritePacketAsync(stream, packet, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<Packet> LoginAsync(
        object loginPayload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(loginPayload);
        if (!IsConnected)
            throw new InvalidOperationException("Client is not connected.");

        Guid requestId = Guid.NewGuid();
        var packet = new Packet
        {
            Version = ProtocolConstants.ProtocolVersion,
            Type = "LOGIN_REQUEST",
            RequestId = requestId,
            Payload = JsonSerializer.SerializeToElement(loginPayload)
        };

        SetState(ConnectionState.Authenticating);

        try
        {
            Packet response = await SendAndWaitForResponseAsync(
                requestId,
                packet,
                timeout ?? TimeSpan.FromSeconds(5),
                cancellationToken).ConfigureAwait(false);

            if (string.Equals(response.Type, "LOGIN_OK", StringComparison.OrdinalIgnoreCase))
            {
                bool needsProfile = TryGetNeedsProfileSetup(response.Payload);
                SetState(needsProfile ? ConnectionState.SettingUpProfile : ConnectionState.Connected);
                return response;
            }

            SetState(ConnectionState.Disconnected);
            throw new InvalidOperationException($"Login failed with packet type '{response.Type}'.");
        }
        catch
        {
            if (State == ConnectionState.Authenticating)
                SetState(ConnectionState.Disconnected);
            throw;
        }
    }

    public async Task<Packet> SetupProfileAsync(
        object profilePayload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(profilePayload);
        if (!IsConnected)
            throw new InvalidOperationException("Client is not connected.");

        Guid requestId = Guid.NewGuid();
        var packet = new Packet
        {
            Version = ProtocolConstants.ProtocolVersion,
            Type = "PROFILE_SETUP_REQUEST",
            RequestId = requestId,
            Payload = JsonSerializer.SerializeToElement(profilePayload)
        };

        SetState(ConnectionState.SettingUpProfile);

        Packet response = await SendAndWaitForResponseAsync(
            requestId,
            packet,
            timeout ?? TimeSpan.FromSeconds(5),
            cancellationToken).ConfigureAwait(false);

        if (string.Equals(response.Type, "PROFILE_OK", StringComparison.OrdinalIgnoreCase))
        {
            SetState(ConnectionState.Connected);
            return response;
        }

        throw new InvalidOperationException($"Profile setup failed with packet type '{response.Type}'.");
    }

    private async Task<Packet> SendAndWaitForResponseAsync(
        Guid requestId,
        Packet packet,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<Packet>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingAuthRequests[requestId] = tcs;

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        await using var registration = timeoutCts.Token.Register(() =>
            tcs.TrySetCanceled(timeoutCts.Token));

        try
        {
            await SendPacketAsync(packet, timeoutCts.Token).ConfigureAwait(false);
            return await tcs.Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException ex)
            when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException($"Authentication request timed out after {timeout.TotalSeconds:0.#}s.", ex);
        }
        finally
        {
            _pendingAuthRequests.TryRemove(requestId, out _);
        }
    }

    private void OnAuthResponseReceived(Packet packet)
    {
        if (packet.RequestId is Guid reqId && _pendingAuthRequests.TryRemove(reqId, out var tcs))
        {
            tcs.TrySetResult(packet);
        }
    }

    private static bool TryGetNeedsProfileSetup(JsonElement payload)
    {
        if (payload.ValueKind != JsonValueKind.Object)
            return false;

        foreach (var propName in new[] { "needsProfileSetup", "NeedsProfileSetup", "requiresProfileSetup", "RequiresProfileSetup" })
        {
            if (payload.TryGetProperty(propName, out var prop) && prop.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return prop.GetBoolean();
        }

        return false;
    }

    private void CancelAllPendingAuthRequests()
    {
        foreach (var key in _pendingAuthRequests.Keys.ToArray())
        {
            if (_pendingAuthRequests.TryRemove(key, out var tcs))
                tcs.TrySetCanceled();
        }
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                Packet? packet = await FrameCodec.ReadPacketAsync(stream, cancellationToken).ConfigureAwait(false);
                if (packet is null)
                {
                    break;
                }

                _dispatcher.Dispatch(packet);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Dừng chủ động khi ngắt kết nối / Dispose
        }
        catch (Exception ex)
        {
            TransportFaulted?.Invoke(ex);
        }
        finally
        {
            CancelAllPendingAuthRequests();
            CleanupSocket();
            SetState(ConnectionState.Disconnected);
            Disconnected?.Invoke();
        }
    }

    private void CleanupSocket()
    {
        try { _stream?.Dispose(); } catch { }
        try { _client?.Dispose(); } catch { }
        _stream = null;
        _client = null;
    }

    private void SetState(ConnectionState next)
    {
        if (State == next)
            return;

        State = next;
        StateChanged?.Invoke(next);
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
            return;

        _disposed = true;
        SetState(ConnectionState.Disconnecting);
        CancelAllPendingAuthRequests();

        if (_receiveCts is not null)
        {
            await _receiveCts.CancelAsync().ConfigureAwait(false);
            if (_receiveLoopTask is not null)
            {
                try { await _receiveLoopTask.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
            _receiveCts.Dispose();
            _receiveCts = null;
        }

        CleanupSocket();
        _dispatcher.AuthPacketReceived -= OnAuthResponseReceived;
        _dispatcher.ErrorReceived -= OnAuthResponseReceived;
        SetState(ConnectionState.Disconnected);
        _sendLock.Dispose();
    }
}