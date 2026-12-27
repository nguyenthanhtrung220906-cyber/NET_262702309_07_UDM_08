namespace Chat.Client.State;

public enum MessageStatus
{
    Sending,
    Sent,
    Failed,
    TimedOut,
    Unknown
}