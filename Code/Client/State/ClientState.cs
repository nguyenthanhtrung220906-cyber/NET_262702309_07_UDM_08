using System.Globalization;
using Chat.Shared.Models;

namespace Chat.Client.State;

// Trạng thái chỉ tồn tại trong phiên, tách khỏi hồ sơ công khai của Shared.
public sealed record ContactState(UserInfo User, bool IsOnline, bool HasOpenedChat);

/// <summary>Quản lý liên hệ của một phiên đăng nhập trên luồng giao diện.</summary>
public sealed class ClientState
{
    private static readonly StringComparer NameComparer =
        StringComparer.Create(CultureInfo.GetCultureInfo("vi-VN"), ignoreCase: true);

    private readonly Dictionary<Guid, ContactState> _contacts = new();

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
        CurrentUser = null;
        OnlineRevision = -1;
        _contacts.Clear();
    }

    public ContactState? FindContact(Guid userId) => _contacts.GetValueOrDefault(userId);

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
        return contact;
    }

    // UID luôn là chuỗi 6 chữ số. Dùng UID để xếp thứ tự khi tên trùng nhau.
    public IReadOnlyList<ContactState> GetContacts() => _contacts.Values
        .OrderByDescending(contact => contact.IsOnline)
        .ThenBy(contact => contact.User.DisplayName, NameComparer)
        .ThenBy(contact => contact.User.Uid, StringComparer.Ordinal)
        .ToArray();
}
