using Chat.Shared.Protocol;

namespace Chat.Client.State;

public class PendingMessage
{
    public Guid RequestId { get; init; }
    public TaskCompletionSource<Packet> Completion { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}