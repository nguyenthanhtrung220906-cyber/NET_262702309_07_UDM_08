using System.Collections.Concurrent;
using Chat.Client.Networking;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed record UserSearchSnapshot(
    Guid RequestId,
    long Revision,
    UserSearchResult? User,
    string? ErrorCode,
    string? ErrorMessage)
{
    public bool IsSuccess => User is not null && ErrorCode is null;
}

public sealed class UserSearchService : IDisposable
{
    private readonly ClientConnectionService _connection;
    private readonly ConcurrentDictionary<Guid, PendingSearch> _pending = new();
    private long _revision;
    private bool _disposed;

    public UserSearchService(ClientConnectionService connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _connection.Dispatcher.SearchPacketReceived += HandleSearchResult;
        _connection.Dispatcher.ErrorReceived += HandleError;
        _connection.Disconnected += HandleDisconnected;
    }

    public event Action<UserSearchSnapshot>? SearchCompleted;

    public async Task<UserSearchSnapshot> SearchByUidAsync(
        string uid,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (string.IsNullOrWhiteSpace(uid))
            throw new ArgumentException("UID must not be empty.", nameof(uid));

        Guid requestId = Guid.NewGuid();
        long revision = Interlocked.Increment(ref _revision);
        var pending = new PendingSearch(requestId, revision);

        if (!_pending.TryAdd(requestId, pending))
            throw new InvalidOperationException($"Duplicate search requestId: {requestId}");

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(ProtocolConstants.RequestResponseTimeout);

        try
        {
            var payload = new SearchUserRequest { Uid = uid.Trim() };
            Packet packet = PacketSerializer.CreatePacket(MessageType.SearchUserRequest, payload, requestId);

            await _connection.SendPacketAsync(packet, timeoutCts.Token).ConfigureAwait(false);

            using var reg = timeoutCts.Token.Register(static state =>
            {
                var tcs = (TaskCompletionSource<UserSearchSnapshot>)state!;
                tcs.TrySetCanceled();
            }, pending.Completion);

            UserSearchSnapshot snapshot = await pending.Completion.Task.ConfigureAwait(false);
            SearchCompleted?.Invoke(snapshot);
            return snapshot;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            var timeoutSnapshot = new UserSearchSnapshot(
                requestId,
                revision,
                User: null,
                ErrorCode: ErrorCodes.Timeout,
                ErrorMessage: "Search request timed out.");

            SearchCompleted?.Invoke(timeoutSnapshot);
            throw new TimeoutException(
                $"Timed out waiting for search response ({ProtocolConstants.RequestResponseTimeout.TotalSeconds:0.###}s).");
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private void HandleSearchResult(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out PendingSearch? pending))
            return;

        UserSearchResult? result = TryDeserialize<UserSearchResult>(packet);
        var snapshot = result is not null
            ? new UserSearchSnapshot(requestId, pending.Revision, result, null, null)
            : new UserSearchSnapshot(requestId, pending.Revision, null, ErrorCodes.InvalidPayload, "Invalid search payload.");

        pending.Completion.TrySetResult(snapshot);
    }

    private void HandleError(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out PendingSearch? pending))
            return;

        ErrorPayload? error = TryDeserialize<ErrorPayload>(packet);
        var snapshot = new UserSearchSnapshot(
            requestId,
            pending.Revision,
            User: null,
            ErrorCode: error?.Code ?? ErrorCodes.Unknown,
            ErrorMessage: error?.Message ?? "Search failed.");

        pending.Completion.TrySetResult(snapshot);
    }

    private void HandleDisconnected()
    {
        foreach (Guid key in _pending.Keys.ToArray())
        {
            if (_pending.TryRemove(key, out PendingSearch? pending))
            {
                var snapshot = new UserSearchSnapshot(
                    key,
                    pending.Revision,
                    User: null,
                    ErrorCode: ErrorCodes.Disconnected,
                    ErrorMessage: "Connection lost before search response.");

                pending.Completion.TrySetTrySetResultSafe(snapshot);
            }
        }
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
        _connection.Dispatcher.SearchPacketReceived -= HandleSearchResult;
        _connection.Dispatcher.ErrorReceived -= HandleError;
        _connection.Disconnected -= HandleDisconnected;
        HandleDisconnected();
    }

    private sealed record PendingSearch(Guid RequestId, long Revision)
    {
        public TaskCompletionSource<UserSearchSnapshot> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

file static class TaskCompletionSourceExtensions
{
    public static void TrySetTrySetResultSafe<T>(this TaskCompletionSource<T> tcs, T value) =>
        tcs.TrySetResult(value);
}