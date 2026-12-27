using Chat.Shared.Protocol.DTOs;

namespace Chat.Client.State;

public sealed class PendingMessage
{
    public PendingMessage(Guid requestId, Guid receiverId, string messageType, DateTimeOffset createdAtUtc)
    {
        RequestId = requestId;
        ReceiverId = receiverId;
        MessageType = messageType;
        CreatedAtUtc = createdAtUtc;
        Status = MessageStatus.Sending;
    }

    public Guid RequestId { get; }
    public Guid ReceiverId { get; }
    public string MessageType { get; }
    public DateTimeOffset CreatedAtUtc { get; }
    public MessageStatus Status { get; set; }
    public TaskCompletionSource<AckPayload> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}