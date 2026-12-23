using System.Collections.Concurrent;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Client.Services;

public enum MessageStatus
{
    Sending,
    Sent,
    Failed,
    Unknown
}

public sealed record PendingMessage(
    Guid RequestId,
    Guid ReceiverId,
    string Content,
    DateTimeOffset CreatedAt,
    MessageStatus Status);

public sealed class MessageService
{
    private readonly ClientConnectionService _connection;
    private readonly ConcurrentDictionary<Guid, PendingMessage> _pending = new();

    public event Action<PendingMessage>? PendingUpdated;
    public event Action<Guid, ChatMessage>? MessageConfirmed;
    public event Action<Guid, ErrorPayload>? MessageFailed;

    public MessageService(
        ClientConnectionService connection,
        ReceiveDispatcher dispatcher)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        ArgumentNullException.ThrowIfNull(dispatcher);

        dispatcher.AckReceived += HandleAck;
        dispatcher.ErrorReceived += HandleError;
    }

    public async Task<Guid> SendTextAsync(Guid receiverId, string content)
    {
        var requestId = Guid.NewGuid();
        var pending = new PendingMessage(
            requestId,
            receiverId,
            content,
            DateTimeOffset.UtcNow,
            MessageStatus.Sending);

        _pending[requestId] = pending;
        PendingUpdated?.Invoke(pending);

        var packet = PacketSerializer.CreatePacket(
            MessageType.ChatSend,
            new ChatSendRequest
            {
                ReceiverId = receiverId,
                Content = content
            },
            requestId);

        await SendAndTrackTimeoutAsync(requestId, packet);
        return requestId;
    }

    public async Task<Guid> SendReplyAsync(Guid receiverId, Guid replyToMessageId, string content)
    {
        var requestId = Guid.NewGuid();
        var pending = new PendingMessage(
            requestId,
            receiverId,
            content,
            DateTimeOffset.UtcNow,
            MessageStatus.Sending);

        _pending[requestId] = pending;
        PendingUpdated?.Invoke(pending);

        var packet = PacketSerializer.CreatePacket(
            MessageType.ReplySend,
            new ReplySendRequest
            {
                ReceiverId = receiverId,
                ReplyToMessageId = replyToMessageId,
                Content = content
            },
            requestId);

        await SendAndTrackTimeoutAsync(requestId, packet);
        return requestId;
    }

    public async Task<Guid> SendForwardAsync(Guid receiverId, Guid sourceMessageId)
    {
        var requestId = Guid.NewGuid();
        var pending = new PendingMessage(
            requestId,
            receiverId,
            string.Empty,
            DateTimeOffset.UtcNow,
            MessageStatus.Sending);

        _pending[requestId] = pending;
        PendingUpdated?.Invoke(pending);

        var packet = PacketSerializer.CreatePacket(
            MessageType.ForwardSend,
            new ForwardSendRequest
            {
                ReceiverId = receiverId,
                SourceMessageId = sourceMessageId
            },
            requestId);

        await SendAndTrackTimeoutAsync(requestId, packet);
        return requestId;
    }

    private async Task SendAndTrackTimeoutAsync(Guid requestId, Packet packet)
    {
        try
        {
            await _connection.SendPacketAsync(packet);
            _ = MonitorTimeoutAsync(requestId);
        }
        catch
        {
            MarkStatus(requestId, MessageStatus.Failed);
            throw;
        }
    }

    private async Task MonitorTimeoutAsync(Guid requestId)
    {
        await Task.Delay(ProtocolConstants.RequestResponseTimeout);

        if (_pending.TryGetValue(requestId, out var current)
            && current.Status == MessageStatus.Sending)
        {
            MarkStatus(requestId, MessageStatus.Unknown);
        }
    }

    private void HandleAck(Guid? requestId, AckPayload payload)
    {
        if (requestId is null)
        {
            return;
        }

        if (_pending.TryRemove(requestId.Value, out var pending))
        {
            var updated = pending with { Status = MessageStatus.Sent };
            PendingUpdated?.Invoke(updated);
        }

        MessageConfirmed?.Invoke(requestId.Value, payload.Message);
    }

    private void HandleError(Guid? requestId, ErrorPayload error)
    {
        if (requestId is null)
        {
            return;
        }

        if (error.Code == ErrorCodes.DeliveryUncertain)
        {
            MarkStatus(requestId.Value, MessageStatus.Unknown);
        }
        else
        {
            MarkStatus(requestId.Value, MessageStatus.Failed);
        }

        MessageFailed?.Invoke(requestId.Value, error);
    }

    private void MarkStatus(Guid requestId, MessageStatus status)
    {
        if (_pending.TryGetValue(requestId, out var current))
        {
            var updated = current with { Status = status };
            _pending[requestId] = updated;
            PendingUpdated?.Invoke(updated);
        }
    }

    public void ClearSession()
    {
        _pending.Clear();
    }
}
