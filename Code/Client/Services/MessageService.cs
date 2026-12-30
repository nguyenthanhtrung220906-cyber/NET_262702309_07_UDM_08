using System.Collections.Concurrent;
using System.Net.Sockets;
using Chat.Client.Networking;
using Chat.Client.State;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Services;

public sealed class ProtocolErrorException : Exception
{
    public string Code { get; }
    public string? Detail { get; }

    public ProtocolErrorException(string code, string? message = null, string? detail = null)
        : base(message ?? code)
    {
        Code = string.IsNullOrWhiteSpace(code) ? ErrorCodes.InternalError : code;
        Detail = detail;
    }
}

public sealed class MessageService : IDisposable
{
    private readonly ClientConnectionService _connection;
    private readonly ConcurrentDictionary<Guid, PendingMessage> _pending = new();
    private bool _disposed;

    public MessageService(ClientConnectionService connection)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _connection.Dispatcher.AckReceived += HandleAckPacket;
        _connection.Dispatcher.ErrorReceived += HandleErrorPacket;
        _connection.Disconnected += HandleDisconnected;
    }

    public event Action<Guid, MessageStatus, string?>? MessageStatusChanged;

    public Task<AckPayload> SendChatAsync(
        Guid receiverId,
        string content,
        CancellationToken cancellationToken = default)
    {
        ValidateSendInputs(receiverId, content: content);
        var payload = new ChatSendRequest
        {
            ReceiverId = receiverId,
            Content = content.Trim()
        };
        return SendAndCorrelateAsync(MessageType.ChatSend, payload, cancellationToken);
    }

    public Task<AckPayload> SendReplyAsync(
        Guid receiverId,
        Guid replyToMessageId,
        string content,
        CancellationToken cancellationToken = default)
    {
        ValidateSendInputs(receiverId, content: content, linkedMessageId: replyToMessageId, linkedName: nameof(replyToMessageId));
        var payload = new ReplySendRequest
        {
            ReceiverId = receiverId,
            ReplyToMessageId = replyToMessageId,
            Content = content.Trim()
        };
        return SendAndCorrelateAsync(MessageType.ReplySend, payload, cancellationToken);
    }

    public Task<AckPayload> SendForwardAsync(
        Guid receiverId,
        Guid sourceMessageId,
        CancellationToken cancellationToken = default)
    {
        ValidateSendInputs(receiverId, linkedMessageId: sourceMessageId, linkedName: nameof(sourceMessageId));
        var payload = new ForwardSendRequest
        {
            ReceiverId = receiverId,
            SourceMessageId = sourceMessageId
        };
        return SendAndCorrelateAsync(MessageType.ForwardSend, payload, cancellationToken);
    }

    private async Task<AckPayload> SendAndCorrelateAsync<TPayload>(
        string messageType,
        TPayload payload,
        CancellationToken cancellationToken)
        where TPayload : class
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var requestId = Guid.NewGuid();
        var pending = new PendingMessage { RequestId = requestId };
        if (!_pending.TryAdd(requestId, pending))
            throw new InvalidOperationException($"Duplicate pending requestId: {requestId}");

        var sentToWire = false;
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(ProtocolConstants.RequestResponseTimeout);

        try
        {
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Sending, null);
            var packet = PacketSerializer.CreatePacket(messageType, payload, requestId);

            await _connection.SendPacketAsync(packet, timeoutCts.Token).ConfigureAwait(false);
            sentToWire = true;

            using var reg = timeoutCts.Token.Register(
                static state => ((PendingMessage)state!).Completion.TrySetCanceled(),
                pending);

            Packet ackPacket = await pending.Completion.Task.ConfigureAwait(false);
            AckPayload? ack = TryDeserialize<AckPayload>(ackPacket);
            if (ack?.Message is null || ack.Message.MessageId == Guid.Empty)
            {
                MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, ErrorCodes.InvalidRequest);
                throw new ProtocolErrorException(
                    ErrorCodes.InvalidRequest,
                    "ACK missing Message payload.",
                    ErrorCodes.InvalidRequest);
            }

            return ack;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _pending.TryRemove(requestId, out _);
            var status = sentToWire ? MessageStatus.Unknown : MessageStatus.Failed;
            var code = sentToWire ? ErrorCodes.DeliveryUncertain : ErrorCodes.InvalidRequest;
            MessageStatusChanged?.Invoke(requestId, status, code);
            throw new ProtocolErrorException(code, "Timed out waiting for ACK.", code);
        }
        catch (Exception ex) when (sentToWire && (ex is IOException or SocketException))
        {
            _pending.TryRemove(requestId, out _);
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Unknown, ErrorCodes.DeliveryUncertain);
            throw new ProtocolErrorException(ErrorCodes.DeliveryUncertain, ex.Message, ErrorCodes.DeliveryUncertain);
        }
        catch (ProtocolErrorException)
        {
            _pending.TryRemove(requestId, out _);
            throw;
        }
        catch
        {
            _pending.TryRemove(requestId, out _);
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, ErrorCodes.InternalError);
            throw;
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private void HandleAckPacket(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out var pending))
            return;

        AckPayload? ack = TryDeserialize<AckPayload>(packet);
        if (ack?.Message is null || ack.Message.MessageId == Guid.Empty)
        {
            MessageStatusChanged?.Invoke(requestId, MessageStatus.Failed, ErrorCodes.InvalidRequest);
            pending.Completion.TrySetException(
                new ProtocolErrorException(ErrorCodes.InvalidRequest, "ACK missing Message payload.", ErrorCodes.InvalidRequest));
            return;
        }

        MessageStatusChanged?.Invoke(requestId, MessageStatus.Sent, null);
        pending.Completion.TrySetResult(packet);
    }

    private void HandleErrorPacket(Packet packet)
    {
        if (packet.RequestId is not Guid requestId)
            return;

        if (!_pending.TryRemove(requestId, out var pending))
            return;

        ErrorPayload? error = TryDeserialize<ErrorPayload>(packet);
        var code = string.IsNullOrWhiteSpace(error?.Code) ? ErrorCodes.InternalError : error.Code;
        var mappedStatus = string.Equals(code, ErrorCodes.DeliveryUncertain, StringComparison.Ordinal)
            ? MessageStatus.Unknown
            : MessageStatus.Failed;

        MessageStatusChanged?.Invoke(requestId, mappedStatus, code);
        pending.Completion.TrySetException(
            new ProtocolErrorException(code, error?.Message ?? "Server returned ERROR.", code));
    }

    private void HandleDisconnected()
    {
        foreach (var requestId in _pending.Keys.ToArray())
        {
            if (!_pending.TryRemove(requestId, out var pending))
                continue;

            MessageStatusChanged?.Invoke(requestId, MessageStatus.Unknown, ErrorCodes.DeliveryUncertain);
            pending.Completion.TrySetException(
                new ProtocolErrorException(
                    ErrorCodes.DeliveryUncertain,
                    "Connection lost while waiting for ACK.",
                    ErrorCodes.DeliveryUncertain));
        }
    }

    private static void ValidateSendInputs(
        Guid receiverId,
        string? content = null,
        Guid? linkedMessageId = null,
        string linkedName = "messageId")
    {
        if (receiverId == Guid.Empty)
            throw new ArgumentException("ReceiverId must not be empty.", nameof(receiverId));

        if (content is not null && string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Message content must not be empty.", nameof(content));

        if (linkedMessageId.HasValue && linkedMessageId.Value == Guid.Empty)
            throw new ArgumentException($"{linkedName} must not be empty.", linkedName);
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
        _connection.Dispatcher.AckReceived -= HandleAckPacket;
        _connection.Dispatcher.ErrorReceived -= HandleErrorPacket;
        _connection.Disconnected -= HandleDisconnected;
        HandleDisconnected();
    }
}