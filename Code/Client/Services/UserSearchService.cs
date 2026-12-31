using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text.Json;
using Chat.Client.Forms;
using Chat.Client.Networking;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed class UserSearchService : IUserSearchService, IDisposable
{
    private readonly ClientConnectionService _connection;
    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<Packet>> _pending = new();
    private bool _disposed;

    public UserSearchService(ClientConnectionService connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _connection.Dispatcher.SearchPacketReceived += HandleSearchPacket;
        _connection.Dispatcher.ErrorReceived += HandleErrorPacket;
        _connection.Disconnected += HandleDisconnected;
    }

    public async Task<UserSearchReply> SearchAsync(
        Guid requestId,
        SearchUserRequest request,
        CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);

        var effectiveRequestId = requestId == Guid.Empty ? Guid.NewGuid() : requestId;
        var normalizedUid = NormalizeAndValidateUid(request.Uid);

        var tcs = new TaskCompletionSource<Packet>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_pending.TryAdd(effectiveRequestId, tcs))
            throw new InvalidOperationException($"Duplicate pending search requestId: {effectiveRequestId}");

        var sentToWire = false;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeoutCts.CancelAfter(ProtocolConstants.RequestResponseTimeout);

        try
        {
            var payload = new SearchUserRequest { Uid = normalizedUid };
            var packet = PacketSerializer.CreatePacket(MessageType.SearchUserRequest, payload, effectiveRequestId);

            await _connection.SendPacketAsync(packet, timeoutCts.Token).ConfigureAwait(false);
            sentToWire = true;

            using var reg = timeoutCts.Token.Register(
                static state => ((TaskCompletionSource<Packet>)state!).TrySetCanceled(),
                tcs);

            var responsePacket = await tcs.Task.ConfigureAwait(false);
            return ParseSearchResult(effectiveRequestId, responsePacket);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            _pending.TryRemove(effectiveRequestId, out _);
            var code = sentToWire ? ErrorCodes.DeliveryUncertain : ErrorCodes.InvalidRequest;
            throw new TimeoutException($"Search request {effectiveRequestId} timed out ({code}).");
        }
        catch (Exception ex) when (sentToWire && (ex is IOException or SocketException))
        {
            _pending.TryRemove(effectiveRequestId, out _);
            throw new IOException($"Connection lost while waiting for search response ({ErrorCodes.DeliveryUncertain}).", ex);
        }
        catch (ProtocolErrorException ex)
        {
            _pending.TryRemove(effectiveRequestId, out _);
            return new UserSearchReply(effectiveRequestId, null, ex.Code);
        }
        catch
        {
            _pending.TryRemove(effectiveRequestId, out _);
            throw;
        }
        finally
        {
            _pending.TryRemove(effectiveRequestId, out _);
        }
    }

    private void HandleSearchPacket(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out var tcs))
            return;

        tcs.TrySetResult(packet);
    }

    private void HandleErrorPacket(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out var tcs))
            return;

        var error = TryDeserialize<ErrorPayload>(packet);
        var code = string.IsNullOrWhiteSpace(error?.Code) ? ErrorCodes.InternalError : error.Code;
        tcs.TrySetException(new ProtocolErrorException(code, error?.Message ?? "Search failed.", code));
    }

    private void HandleDisconnected()
    {
        foreach (var requestId in _pending.Keys.ToArray())
        {
            if (!_pending.TryRemove(requestId, out var tcs))
                continue;

            tcs.TrySetException(
                new IOException($"Disconnected while waiting for search response ({ErrorCodes.DeliveryUncertain})."));
        }
    }

    private static string NormalizeAndValidateUid(string? uid)
    {
        var trimmed = uid?.Trim() ?? string.Empty;
        if (trimmed.Length != ProtocolConstants.UidLength)
            throw new ArgumentException($"UID must be exactly {ProtocolConstants.UidLength} digits.", nameof(uid));

        for (var i = 0; i < trimmed.Length; i++)
        {
            if (!char.IsAsciiDigit(trimmed[i]))
                throw new ArgumentException("UID must contain ASCII digits only.", nameof(uid));
        }

        return trimmed;
    }

    private static UserSearchReply ParseSearchResult(Guid requestId, Packet packet)
    {
        var payload = packet.Payload;
        if (payload.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return new UserSearchReply(requestId, null, ErrorCodes.InvalidRequest);

        var result = TryDeserialize<UserSearchResult>(packet);
        if (result is null)
            return new UserSearchReply(requestId, null, ErrorCodes.InvalidRequest);

        return new UserSearchReply(requestId, result, null);
    }

    private static TPayload? TryDeserialize<TPayload>(Packet packet) where TPayload : class
    {
        try
        {
            return PacketSerializer.DeserializePayload<TPayload>(packet);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _connection.Dispatcher.SearchPacketReceived -= HandleSearchPacket;
        _connection.Dispatcher.ErrorReceived -= HandleErrorPacket;
        _connection.Disconnected -= HandleDisconnected;
        HandleDisconnected();
    }
}