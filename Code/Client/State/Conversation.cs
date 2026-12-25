using Chat.Shared.Models;

namespace Chat.Client.State;

/// <summary>Một cuộc trò chuyện riêng trong phiên, định danh bằng UserId của đối phương.</summary>
public sealed class Conversation
{
    private readonly List<ChatMessage> _messages = new();

    // Cùng một thứ tự cho lịch sử riêng và giới hạn chung của Client.
    internal static readonly IComparer<ChatMessage> BySequence =
        Comparer<ChatMessage>.Create((a, b) =>
        {
            int order = a.Sequence.CompareTo(b.Sequence);
            return order != 0 ? order : a.MessageId.CompareTo(b.MessageId);
        });

    internal Conversation(ContactState contact)
    {
        Contact = contact;
        Messages = _messages.AsReadOnly();
    }

    internal ContactState Contact { get; set; }
    public Guid OtherUserId => Contact.User.UserId;
    public string OtherUserName => Contact.User.DisplayName;
    public string OtherUid => Contact.User.Uid;
    public int OtherUserAvatarId => Contact.User.AvatarId;
    public bool IsOnline => Contact.IsOnline;
    public IReadOnlyList<ChatMessage> Messages { get; }

    internal void Insert(ChatMessage message)
    {
        // ACK và CHAT_RECEIVE có thể về khác thứ tự cấp Sequence.
        int index = _messages.BinarySearch(message, BySequence);
        if (index < 0) _messages.Insert(~index, message);
    }

    internal void RemoveOldest() => _messages.RemoveAt(0);

    internal void Clear() => _messages.Clear();
}
