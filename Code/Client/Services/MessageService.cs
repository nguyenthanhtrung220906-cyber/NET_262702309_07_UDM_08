using System.Collections.Concurrent;
using System.IO;
using Chat.Client.Networking;
using Chat.Client.State;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed class MessageService : IDisposable
{
    private readonly ClientConnectionService _connection;
    private readonly ConcurrentDictionary<Guid, PendingMessage> _pending = new();
    private bool _disposed;

    public MessageService(ClientConnectionService connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _connection.Dispatcher.AckReceived += HandleAck;
        _connection.Dispatcher.ChatPacketReceived += HandleChatReceive;
        _connection.Dispatcher.ErrorReceived += HandleError;
        _connection.Disconnected += HandleDisconnected;
    }

    public event Action<ChatReceivePayload>? MessageReceived;
    public event Action<Guid, MessageStatus, string?>? MessageStatusChanged;

    public Task<AckPayload> SendChatAsync(
        Guid receiverId,
        string content,
        CancellationToken cancellationToken = default) =>
        SendAndWaitAckAsync(
            MessageType.ChatSend,
            receiverId,
            new ChatSendRequest { ReceiverId = receiverId, Content = content },
            cancellationToken);

    public Task<AckPayload> SendReplyAsync(
        Guid receiverId,
        Guid replyToMessageId,
        string content,
        CancellationToken cancellationToken = default) =>
        SendAndWaitAckAsync(
            MessageType.ReplySend,
            receiverId,
            new ReplySendRequest
            {
                ReceiverId = receiverId,
                ReplyToMessageId = replyToMessageId,
                Content = content
            },
            cancellationToken);

    public Task<AckPayload> SendForwardAsync(
        Guid receiverId,
        Guid sourceMessageId,
        CancellationToken cancellationToken = default) =>
        SendAndWaitAckAsync(
            MessageType.ForwardSend,
            receiverId,
            new ForwardSendRequest
            {
                ReceiverId = receiverId,
                SourceMessageId = sourceMessageId
            },
            cancellationToken);

    private async Task<AckPayload> SendAndWaitAckAsync<TPayload>(
    string messageType,
    Guid receiverId,
    TPayload payload,
    CancellationToken cancellationToken)
    where TPayload : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        Guid requestId = Guid.NewGuid();
        var pending = new PendingMessage(requestId, receiverId, messageType, DateTimeOffset.UtcNow);

        if (!_pending.TryAdd(requestId, pending))
            throw new InvalidOperationException($"Duplicate pending requestId: {requestId}");

        MessageStatusChanged?.Invoke(requestId, MessageStatus.Sending, null);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(ProtocolConstants.RequestResponseTimeout);

        try
        {
            Packet packet = PacketSerializer.CreatePacket(messageType, payload, requestId);
            await _connection.SendPacketAsync(packet, timeoutCts.Token).ConfigureAwait(false);

            using var registration = timeoutCts.Token.Register(static state =>
            {
                var tcs = (TaskCompletionSource<AckPayload>)state!;
                tcs.TrySetCanceled();
            }, pending.Completion);

            AckPayload ack = await pending.Completion.Task.ConfigureAwait(false);
            pending.Status = MessageStatus.Sent;
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Sent, ack.Message.MessageId.ToString());
            return ack;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            pending.Status = MessageStatus.TimedOut;
            MessageStatusChanged?.Invoke(requestId, MessageStatus.TimedOut, "Request timed out.");
            throw new TimeoutException(
                $"Timed out waiting for ACK ({ProtocolConstants.RequestResponseTimeout.TotalSeconds:0.###}s) for {requestId}.");
        }
        catch
        {
            if (pending.Status == MessageStatus.Sending)
            {
                pending.Status = MessageStatus.Failed;
                MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, "Send failed.");
            }
            throw;
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private void HandleAck(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out PendingMessage? pending))
            return;

        AckPayload? ack = TryDeserialize<AckPayload>(packet);
        if (ack is null)
        {
            pending.Status = MessageStatus.Failed;
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, "Invalid ACK payload.");
            pending.Completion.TrySetException(new InvalidOperationException("Invalid ACK payload."));
            return;
        }

        pending.Status = MessageStatus.Sent;
        pending.Completion.TrySetResult(ack);
    }

    private void HandleChatReceive(Packet packet)
    {
        ChatReceivePayload? payload = TryDeserialize<ChatReceivePayload>(packet);
        if (payload is not null)
            MessageReceived?.Invoke(payload);
    }

    private void HandleError(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out PendingMessage? pending))
            return;

        ErrorPayload? error = TryDeserialize<ErrorPayload>(packet);
        string message = error?.Message ?? error?.Code ?? "Server returned an error.";

        pending.Status = MessageStatus.Failed;
        MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, message);
        pending.Completion.TrySetException(new InvalidOperationException(message));
    }

    private void HandleDisconnected()
    {
        foreach (Guid key in _pending.Keys.ToArray())
        {
            if (_pending.TryRemove(key, out PendingMessage? pending))
            {
                pending.Status = MessageStatus.Failed;
                MessageStatusChanged?.Invoke(key, MessageStatus.Failed, "Disconnected before ACK.");
                pending.Completion.TrySetException(new IOException("Connection closed before ACK was received."));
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
        _connection.Dispatcher.AckReceived -= HandleAck;
        _connection.Dispatcher.ChatPacketReceived -= HandleChatReceive;
        _connection.Dispatcher.ErrorReceived -= HandleError;
        _connection.Disconnected -= HandleDisconnected;
        HandleDisconnected();
    }
}