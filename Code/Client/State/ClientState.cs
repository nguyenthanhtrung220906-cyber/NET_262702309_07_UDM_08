using System.Globalization;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Client.State;

// Trạng thái chỉ tồn tại trong phiên, tách khỏi hồ sơ công khai của Shared.
public sealed record ContactState(UserInfo User, bool IsOnline, bool HasOpenedChat);

/// <summary>Quản lý liên hệ và lịch sử của một phiên đăng nhập trên luồng giao diện.</summary>
public sealed class ClientState
{
    private static readonly StringComparer NameComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), ignoreCase: true);

    private Dictionary<Guid, ContactState> _contacts = new();

    private sealed record UidQuery(Guid RequestId, string Uid, long Revision);
    private UidQuery? _query;
    public UserSearchResult? SearchResult { get; private set; }

    private readonly Dictionary<Guid, Conversation> _conversations = new();
    private readonly HashSet<Guid> _messageIds = new();
    private readonly SortedSet<ChatMessage> _history = new(Conversation.BySequence);

    public int ConversationCount => _conversations.Count;
    public int ConfirmedMessageCount => _history.Count;
    public UserInfo? CurrentUser { get; private set; }

    // Revision 0 vẫn hợp lệ khi nhận USER_LIST đầu tiên.
    public long OnlineRevision { get; private set; } = -1;

    public void StartSession(UserInfo currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);
        if (currentUser.UserId == Guid.Empty)
            throw new ArgumentException("Thiếu UserId của người đăng nhập.", nameof(currentUser));

        EndSession();
        CurrentUser = currentUser;
    }

    public void EndSession()
    {
        ClearSearch();
        CurrentUser = null;
        OnlineRevision = -1;
        _contacts.Clear();
        foreach (var conversation in _conversations.Values)
            conversation.Clear();
        _conversations.Clear();
        _messageIds.Clear();
        _history.Clear();
    }

    public ContactState? FindContact(Guid userId) => _contacts.GetValueOrDefault(userId);

    /// <summary>
    /// Áp dụng toàn bộ USER_LIST trên luồng giao diện.
    /// Trả về true khi đã nhận bản mới và cần cập nhật danh sách hiển thị.
    /// </summary>
    public bool ApplyUserList(UserListPayload snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (CurrentUser is null || snapshot.Revision <= OnlineRevision || snapshot.Users is null)
            return false;

        // Tạo danh sách riêng để gói không hợp lệ không làm thay đổi một phần dữ liệu.
        var next = new Dictionary<Guid, ContactState>();
        foreach (var user in snapshot.Users)
        {
            if (user is null || user.UserId == Guid.Empty)
                return false;
            if (user.UserId == CurrentUser.UserId)
                continue;

            bool opened = FindContact(user.UserId)?.HasOpenedChat == true;
            next[user.UserId] = new ContactState(user, IsOnline: true, HasOpenedChat: opened);
        }

        // Người vắng mặt đã ngoại tuyến. Chỉ giữ liên hệ đã mở chat trong phiên.
        foreach (var (id, contact) in _contacts)
        {
            if (contact.HasOpenedChat && !next.ContainsKey(id))
                next.Add(id, contact with { IsOnline = false });
        }

        _contacts = next;
        // Mọi cuộc trò chuyện đều giữ một liên hệ, kể cả khi đã ngoại tuyến.
        foreach (var (id, conversation) in _conversations)
            conversation.Contact = next[id];
        OnlineRevision = snapshot.Revision;
        if (SearchResult is { } visible)
            SearchResult = ResultFromSnapshot(visible.User);
        return true;
    }

    public static bool IsValidUid(string? uid) =>
        uid is { Length: ProtocolConstants.UidLength } && uid.All(char.IsAsciiDigit);

    public void ClearSearch()
    {
        _query = null;
        SearchResult = null;
    }

    public Guid? BeginUserSearch(string uid)
    {
        ClearSearch();
        if (CurrentUser is null || !IsValidUid(uid) || uid == CurrentUser.Uid) return null;
        _query = new UidQuery(Guid.NewGuid(), uid, OnlineRevision);
        return _query.RequestId;
    }

    // Chỉ cập nhật thẻ kết quả. Chưa thêm liên hệ hoặc mở hội thoại khi người dùng chưa bấm Chat.
    public bool TryApplySearchResult(Guid requestId, UserSearchResult result)
    {
        if (_query is not { } query || query.RequestId != requestId) return false;
        _query = null;
        if (CurrentUser is null || result?.User is not { } user || user.Uid != query.Uid
            || user.UserId == Guid.Empty || user.UserId == CurrentUser.UserId
            || string.IsNullOrWhiteSpace(user.DisplayName)) return false;

        if (FindContact(user.UserId) is { } known && known.User.Uid != user.Uid) return false;
        if (_contacts.Values.Any(c => c.User.Uid == user.Uid && c.User.UserId != user.UserId)) return false;

        // USER_LIST nhận sau lúc gửi yêu cầu có độ ưu tiên cao hơn isOnline trong kết quả.
        SearchResult = OnlineRevision > query.Revision ? ResultFromSnapshot(user) : result;
        return true;
    }

    private UserSearchResult ResultFromSnapshot(UserInfo user)
    {
        var contact = FindContact(user.UserId);
        return new UserSearchResult
        {
            User = contact?.IsOnline == true ? contact.User : user,
            IsOnline = contact?.IsOnline == true
        };
    }

    public ContactState? OpenSearchResult()
    {
        if (SearchResult is not { } result) return null;
        // UpdateContact tái sử dụng Conversation theo UserId, kể cả khi hồ sơ thay đổi.
        var contact = UpdateContact(result.User, result.IsOnline, openChat: true);
        ClearSearch();
        return contact;
    }

    /// <summary>
    /// Đánh dấu openChat khi mở chat hoặc nhận tin đầu tiên từ liên hệ.
    /// Trả về null nếu người dùng không thuộc danh sách cần hiển thị.
    /// </summary>
    public ContactState? UpdateContact(UserInfo user, bool isOnline, bool openChat = false)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (CurrentUser is null || user.UserId == Guid.Empty || user.UserId == CurrentUser.UserId)
            return null;

        bool hasOpenedChat = openChat || FindContact(user.UserId)?.HasOpenedChat == true;
        if (!isOnline && !hasOpenedChat)
        {
            _contacts.Remove(user.UserId);
            return null;
        }

        var contact = new ContactState(user, isOnline, hasOpenedChat);
        _contacts[user.UserId] = contact;
        if (_conversations.TryGetValue(user.UserId, out var existing))
            existing.Contact = contact;
        else if (openChat)
            _conversations.Add(user.UserId, new Conversation(contact));
        return contact;
    }

    public Conversation? FindConversation(Guid otherUserId) =>
        _conversations.GetValueOrDefault(otherUserId);

    /// <summary>Chỉ lưu tin đã được Server xác nhận qua CHAT_RECEIVE hoặc ACK.</summary>
    public bool TryAddConfirmedMessage(ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (CurrentUser is null || message.MessageId == Guid.Empty || message.Sequence < 0
            || message.SenderId == Guid.Empty || message.ReceiverId == Guid.Empty
            || message.SenderId == message.ReceiverId || _messageIds.Contains(message.MessageId))
            return false;

        bool outgoing = message.SenderId == CurrentUser.UserId;
        if (!outgoing && message.ReceiverId != CurrentUser.UserId) return false;

        Guid otherId = outgoing ? message.ReceiverId : message.SenderId;
        var contact = FindContact(otherId);
        // ACK không chứa hồ sơ người nhận. Chỉ nhận ACK cho đích đã biết trong phiên.
        if (outgoing && contact is null) return false;

        // Giới hạn tính chung mọi hội thoại. Tin đến quá muộn có thể chính là tin cũ nhất.
        if (_history.Count == ProtocolConstants.ClientMessageCapacity)
        {
            var oldest = _history.Min!;
            if (Conversation.BySequence.Compare(message, oldest) <= 0) return false;

            Guid owner = oldest.SenderId == CurrentUser.UserId ? oldest.ReceiverId : oldest.SenderId;
            _conversations[owner].RemoveOldest();
            _messageIds.Remove(oldest.MessageId);
            _history.Remove(oldest);
        }

        if (!_conversations.TryGetValue(otherId, out var conversation))
        {
            // Tin nhận có thể tới trước USER_LIST. Không tự suy đoán người gửi đang online.
            var user = contact?.User ?? new UserInfo
            {
                UserId = message.SenderId,
                Uid = message.SenderUid,
                DisplayName = message.SenderName,
                AvatarId = message.SenderAvatarId
            };
            UpdateContact(user, contact?.IsOnline == true, openChat: true);
            conversation = _conversations[otherId];
        }

        conversation.Insert(message);
        _messageIds.Add(message.MessageId);
        _history.Add(message);
        return true;
    }

    // UID luôn là chuỗi 6 chữ số. Dùng UID để xếp thứ tự khi tên trùng nhau.
    public IReadOnlyList<ContactState> GetContacts() => _contacts.Values
        .OrderByDescending(contact => contact.IsOnline)
        .ThenBy(contact => contact.User.DisplayName, NameComparer)
        .ThenBy(contact => contact.User.Uid, StringComparer.Ordinal)
        .ToArray();
}
