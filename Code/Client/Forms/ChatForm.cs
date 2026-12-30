using System.Runtime.InteropServices;
using Chat.Client.Controls;
using Chat.Client.Services;
using Chat.Client.State;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Client.Forms;

public partial class ChatForm : Form
{
    private readonly AvatarService _avatars = new();
    private readonly ToolStripDropDown _emojiMenu = new() { AutoSize = false };
    private readonly int _uiThreadId = Environment.CurrentManagedThreadId;
    private readonly SynchronizationContext _uiContext;
    private readonly Dictionary<Guid, ContactItem> _contactItems = new();
    private volatile ClientState _state = new();
    private const int HistoryPageSize = 50;
    private readonly System.Windows.Forms.Timer _pendingTimer = new() { Interval = 250 };
    private TextMessageSession? _messages;
    private IUserSearchService? _userSearchService;
    private CancellationTokenSource? _searchCancellation;
    private int _shownConfirmedCount;
    private readonly Panel _historyNavigation = new();
    private readonly Button _older = new();
    private readonly Button _newer = new();
    private readonly Label _range = new();
    private int? _pageEnd;
    private Guid? _contactId;
    private bool _contactOnline;
    private ConnectionState _connectionState = ConnectionState.Disconnected;

    public long OnlineRevision => _state.OnlineRevision;

    // Các thao tác của form được chuyển cho bên quản lý phiên và dịch vụ mạng.
    public event Action? LogoutRequested;
    public event Action? LoginRequested;
    public event Action<Guid, string>? SendRequested;

    public ChatForm()
    {
        InitializeComponent();
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        BindEmptyState(_contactsPanel, _noContacts);
        InitializeHistory();
        _pendingTimer.Tick += (_, _) => _messages?.CheckTimeouts(DateTimeOffset.UtcNow);
        _uidLink.LinkClicked += CopyUid;
        _messageInput.TextChanged += (_, _) => UpdateComposer();
        _sendButton.Click += SendMessage;
        _emojiButton.Click += ShowEmojiPicker;
        _sessionButton.Click += HandleSessionClick;
        Load += (_, _) => SetConnectionState(_connectionState);
        Disposed += (_, _) =>
        {
            _searchCancellation?.Cancel();
            _userSearchService = null;
            _state.EndSession();
            _pendingTimer.Dispose();
            _messages?.Dispose();
            _emojiMenu.Dispose();
            _avatars.Dispose();
        };
    }

    public void SetCurrentUser(UserInfo user)
    {
        var session = new ClientState();
        session.StartSession(user);
        ReplaceSession(session);

        _profileAvatar.Image = _avatars.GetAvatar(user.AvatarId);
        _profileName.Text = user.DisplayName;
        _uidLink.Text = $"UID {user.Uid}   (sao chép)";
        _uidLink.Enabled = true;
    }

    // Chỉ xóa phiên khi đăng xuất hoặc bắt đầu lần đăng nhập mới.
    // SetConnectionState(Disconnected) vẫn cho phép xem lại lịch sử.
    public void EndSession()
    {
        ReplaceSession(new ClientState());
        _profileAvatar.Image = null;
        _profileName.Text = "Tài khoản";
        _uidLink.Text = "Chưa có UID";
        _uidLink.Enabled = false;
        SetConnectionState(ConnectionState.Disconnected);
    }

    private void ReplaceSession(ClientState next)
    {
        ResetSearch();
        _userSearchService = null;
        _pendingTimer.Stop();
        _messages?.Dispose();
        _messages = null;
        _state.EndSession();
        _state = next;
        _uidInput.Clear();
        UpdateSearchButton();
        _messageInput.Clear();
        _replyPreview.Visible = false;
        RefreshContacts(null);
    }

    /// <summary>Gọi sau SetCurrentUser, một lần cho mỗi phiên đăng nhập.</summary>
    public void BindMessageService(IChatMessageService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        if (_state.CurrentUser is null || _messages is not null)
            throw new InvalidOperationException("Cần một phiên mới trước khi gắn dịch vụ tin nhắn.");

        _messages = new TextMessageSession(_state, service, _uiContext);
        _messages.Changed += otherId =>
        {
            if (!_contactItems.ContainsKey(otherId)) RefreshContacts(_contactId);
            if (_contactId == otherId || ActiveMessages.Count != _shownConfirmedCount) ShowHistory();
        };
        _messages.ConnectionLost += () => SetConnectionState(ConnectionState.Disconnected);
        _pendingTimer.Start();
        UpdateComposer();
    }

    public void ApplyUserList(UserListPayload snapshot) => RunInSession(session =>
    {
        if (!session.ApplyUserList(snapshot)) return;
        RefreshContacts(_contactId);
        if (session.SearchResult is { } result) ShowSearchResult(result);
    });

    /// <summary>Nhận ChatMessage từ CHAT_RECEIVE hoặc ACK, giữ nguyên liên hệ đang chọn.</summary>
    public void ApplyConfirmedMessage(ChatMessage message) => RunInSession(session =>
    {
        int previousCount = ActiveMessages.Count;
        if (!session.TryAddConfirmedMessage(message)) return;

        if (message.SenderId != session.CurrentUser!.UserId && !_contactItems.ContainsKey(message.SenderId))
            RefreshContacts(_contactId);

        // Một tin ở hội thoại khác cũng có thể đẩy tin cũ nhất khỏi hội thoại đang mở.
        if (_contactId == message.SenderId || _contactId == message.ReceiverId
            || ActiveMessages.Count != previousCount)
            ShowHistory();
    });

    private void RunInSession(Action<ClientState> action)
    {
        // Một sự kiện chờ trên UI thread có thể thuộc phiên đã kết thúc.
        var session = _state;
        void Apply()
        {
            if (!IsDisposed && !Disposing && session == _state)
                action(session);
        }

        if (Environment.CurrentManagedThreadId == _uiThreadId)
            Apply();
        else
            _uiContext.Post(_ => Apply(), null);
    }

    private void RefreshContacts(Guid? selectedId)
    {
        var contacts = _state.GetContacts();
        _contactsPanel.SuspendLayout();
        try
        {
            foreach (var id in _contactItems.Keys.Where(id => _state.FindContact(id) is null).ToArray())
            {
                _contactItems[id].Dispose();
                _contactItems.Remove(id);
            }

            // WinForms xếp các hàng DockStyle.Top theo thứ tự Z ngược.
            for (int i = contacts.Count - 1; i >= 0; i--)
            {
                var contact = contacts[i];
                var user = contact.User;
                if (!_contactItems.TryGetValue(user.UserId, out var item))
                {
                    item = new ContactItem { Dock = DockStyle.Top };
                    item.ContactSelected += SelectContact;
                    _contactItems.Add(user.UserId, item);
                    _contactsPanel.Controls.Add(item);
                }

                item.Bind(contact, _avatars.GetAvatar(user.AvatarId), user.UserId == selectedId);
                item.TabIndex = i;
                _contactsPanel.Controls.SetChildIndex(item, contacts.Count - 1 - i);
            }
        }
        finally
        {
            _contactsPanel.ResumeLayout(true);
        }

        DisplayActiveContact(selectedId is Guid activeId ? _state.FindContact(activeId) : null);
    }

    private void SelectContact(Guid userId)
    {
        if (_state.FindContact(userId) is { } contact)
            SetActiveContact(contact.User, contact.IsOnline);
    }

    public void SetActiveContact(UserInfo? contact, bool isOnline)
    {
        ContactState? active = null;
        if (contact is not null)
        {
            var previous = _state.FindContact(contact.UserId);
            active = _state.UpdateContact(contact, isOnline, openChat: true);
            if (active is null) return;
            if (previous?.User != contact || previous.IsOnline != isOnline)
            {
                RefreshContacts(contact.UserId);
                return;
            }
        }

        if (_contactId is Guid oldId) _contactItems[oldId].SetSelected(false);
        if (contact is not null) _contactItems[contact.UserId].SetSelected(true);
        DisplayActiveContact(active);
    }

    private void DisplayActiveContact(ContactState? active)
    {
        var contact = active?.User;
        bool isOnline = active?.IsOnline == true;
        bool changed = _contactId != contact?.UserId;
        if (changed)
        {
            _messageInput.Clear();
            _replyPreview.Visible = false;
        }

        _contactId = contact?.UserId;
        _contactOnline = isOnline;
        _contactAvatar.Image = contact is null ? null : _avatars.GetAvatar(contact.AvatarId);
        _contactName.Text = contact?.DisplayName ?? "Trò chuyện riêng";
        _contactDetails.Text = contact is null
            ? "Chưa chọn liên hệ"
            : $"UID {contact.Uid}   •   {(isOnline ? "Trực tuyến" : "Ngoại tuyến")}";
        _emptyConversation.Text = contact is null
            ? "Chọn một liên hệ để bắt đầu trò chuyện."
            : "Chưa có tin nhắn trong cuộc trò chuyện này.";
        if (changed)
        {
            _pageEnd = null;
            ShowHistory();
        }
        UpdateComposer();
    }

    private IReadOnlyList<ChatMessage> ActiveMessages =>
        _contactId is Guid id && _state.FindConversation(id) is { } conversation
            ? conversation.Messages : Array.Empty<ChatMessage>();

    private void InitializeHistory()
    {
        _history.ClientSizeChanged += (_, _) => ResizeRows();
        _historyNavigation.Dock = DockStyle.Top;
        _historyNavigation.Height = LogicalToDeviceUnits(36);
        _historyNavigation.Visible = false;
        _range.Dock = DockStyle.Fill;
        _range.TextAlign = ContentAlignment.MiddleCenter;
        _range.ForeColor = _contactDetails.ForeColor;
        _older.Name = "olderMessages";
        _older.Text = "‹  Tin cũ hơn";
        _older.Dock = DockStyle.Left;
        _newer.Name = "newerMessages";
        _newer.Text = "Tin mới hơn  ›";
        _newer.Dock = DockStyle.Right;
        foreach (var button in new[] { _older, _newer })
        {
            button.Width = LogicalToDeviceUnits(128);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.ForeColor = Color.FromArgb(64, 70, 180);
        }

        _older.Click += (_, _) =>
        {
            _pageEnd = (_pageEnd ?? HistoryCount) - HistoryPageSize;
            ShowHistory();
        };
        _newer.Click += (_, _) =>
        {
            _pageEnd += HistoryPageSize;
            ShowHistory();
        };
        _historyNavigation.Controls.AddRange([_range, _older, _newer]);
        _messagesPanel.Controls.Add(_historyNavigation);
    }

    private int HistoryCount => Math.Min(ProtocolConstants.ClientMessageCapacity, ActiveMessages.Count
        + (_messages?.Outbox.Count(m => m.ReceiverId == _contactId) ?? 0));

    private int RowWidth => Math.Max(LogicalToDeviceUnits(160),
        _history.ClientSize.Width - (_history.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth));

    private void ResizeRows()
    {
        _history.SuspendLayout();
        int width = RowWidth;
        foreach (Control row in _history.Controls) row.Width = width;
        _history.ResumeLayout();
    }

    private void ShowHistory()
    {
        var messages = ActiveMessages;
        _shownConfirmedCount = messages.Count;
        var outgoing = _messages?.Outbox.Where(m => m.ReceiverId == _contactId).ToArray() ?? [];
        int skip = Math.Max(0, messages.Count + outgoing.Length - ProtocolConstants.ClientMessageCapacity);
        int available = messages.Count - skip;
        int total = available + outgoing.Length;
        if (_pageEnd >= total || _pageEnd <= 0) _pageEnd = null;
        int end = _pageEnd ?? total;
        int start = Math.Max(0, end - HistoryPageSize);
        _emptyConversation.Visible = total == 0;
        _historyNavigation.Visible = total > HistoryPageSize;
        _older.Enabled = start > 0;
        _newer.Enabled = end < total;
        _range.Text = total > 0 ? $"Tin {start + 1}–{end} / {total}" : "";
        _history.Visible = total > 0;

        // Dùng lại tối đa 50 hàng. Tin đang chờ không có Sequence giả trong lịch sử.
        var rows = _history.Controls;
        _history.SuspendLayout();
        try
        {
            while (rows.Count > end - start) rows[rows.Count - 1].Dispose();
            for (int i = start; i < end; i++)
            {
                int slot = i - start;
                if (slot == rows.Count) rows.Add(new MessageBubble());
                var row = (MessageBubble)rows[slot];
                row.Width = RowWidth;
                var user = _state.CurrentUser!;
                if (i < available)
                {
                    var message = messages[i + skip];
                    row.Bind(message, user.UserId, _avatars.GetAvatar(message.SenderAvatarId));
                }
                else
                {
                    row.BindOutgoing(outgoing[i - available], _avatars.GetAvatar(user.AvatarId));
                }
            }
        }
        finally { _history.ResumeLayout(true); }
        if (rows.Count > 0) _history.ScrollControlIntoView(rows[rows.Count - 1]);
    }

    public void SetConnectionState(ConnectionState state)
    {
        _connectionState = state;
        if (state == ConnectionState.Disconnected && _messages is not null)
        {
            _messages.MarkDisconnected();
            ShowHistory();
        }
        bool connected = state == ConnectionState.Connected;
        _connectionStatus.Text = state switch
        {
            ConnectionState.Connected => "Đã kết nối",
            ConnectionState.Connecting => "Đang kết nối",
            ConnectionState.Authenticating => "Đang xác thực",
            ConnectionState.SettingUpProfile => "Đang tạo hồ sơ",
            ConnectionState.Disconnecting => "Đang ngắt kết nối",
            _ => _state.CurrentUser is null ? "Chưa kết nối" : "Mất kết nối"
        };
        _connectionStatus.ForeColor = connected ? Color.DarkGreen : Color.SaddleBrown;
        _sessionButton.Text = connected ? "Đăng xuất" : "Đăng nhập lại";
        _sessionButton.Enabled = connected
            ? LogoutRequested is not null
            : state == ConnectionState.Disconnected && LoginRequested is not null;

        if (!connected) ResetSearch();
        UpdateSearchButton();
        UpdateComposer();
    }

    private void HandleSessionClick(object? sender, EventArgs e)
    {
        var request = _connectionState switch
        {
            ConnectionState.Connected => LogoutRequested,
            ConnectionState.Disconnected => LoginRequested,
            _ => null
        };
        if (request is null) return;
        EndSession();
        request();
    }

    /// <summary>Gắn dịch vụ tìm kiếm của phiên sau SetCurrentUser.</summary>
    public void BindUserSearchService(IUserSearchService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        if (_state.CurrentUser is null)
            throw new InvalidOperationException("Cần đăng nhập trước khi gắn dịch vụ tìm UID.");
        ResetSearch();
        _userSearchService = service;
        UpdateSearchButton();
    }

    private void ResetSearch()
    {
        var previous = _searchCancellation;
        _searchCancellation = null;
        _state.ClearSearch();
        _searchResultPanel.Visible = false;
        _resultAvatar.Image = null;
        _resultName.Text = _resultUid.Text = _resultPresence.Text = _searchNotice.Text = "";
        previous?.Cancel();
    }

    private void UpdateSearchButton()
    {
        _uidInput.Enabled = _connectionState == ConnectionState.Connected
            && _state.CurrentUser != null && _userSearchService != null;
        _searchButton.Enabled = _uidInput.Enabled && _searchCancellation is null
            && ClientState.IsValidUid(_uidInput.Text) && _uidInput.Text != _state.CurrentUser?.Uid;
    }

    private void UidInputChanged(object? sender, EventArgs e)
    {
        ResetSearch();
        UpdateSearchButton();
        string uid = _uidInput.Text;
        if (!_uidInput.Enabled || uid.Length == 0) return;
        // Không cắt 7 chữ số thành 6 khi dán, tránh vô tình tìm một người khác.
        if (uid.Length > ProtocolConstants.UidLength || !uid.All(char.IsAsciiDigit))
            ShowSearchNotice(ErrorCodes.InvalidUid);
        else if (uid == _state.CurrentUser?.Uid)
            ShowSearchNotice(ErrorCodes.InvalidReceiver);
    }

    private void UidInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
        e.SuppressKeyPress = true;
        if (e.KeyCode == Keys.Escape)
        {
            if (_uidInput.TextLength == 0) ResetSearch();
            else _uidInput.Clear();
        }
        else if (_searchButton.Enabled) _searchButton.PerformClick();
        else if (!ClientState.IsValidUid(_uidInput.Text)) ShowSearchNotice(ErrorCodes.InvalidUid);
    }

    private async void SearchUid(object? sender, EventArgs e)
    {
        if (!_searchButton.Enabled || _userSearchService is not { } service) return;
        string uid = _uidInput.Text;
        if (_state.BeginUserSearch(uid) is not Guid requestId) return;
        using var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        UpdateSearchButton();
        ShowSearchNotice(null);

        try
        {
            // await trở về UI thread. Không dùng kết quả đã bị hủy, kể cả khi nhập lại cùng UID.
            var reply = await service.SearchAsync(requestId, new SearchUserRequest { Uid = uid }, cancellation.Token)
                .WaitAsync(ProtocolConstants.RequestResponseTimeout, cancellation.Token);
            if (cancellation != _searchCancellation || IsDisposed || Disposing) return;
            if (reply.RequestId != requestId)
                ShowSearchNotice(ErrorCodes.InvalidRequest);
            else if (reply.ErrorCode != null)
                ShowSearchNotice(reply.ErrorCode);
            else if (reply.Result != null && _state.TryApplySearchResult(requestId, reply.Result))
                ShowSearchResult(_state.SearchResult!);
            else
                ShowSearchNotice(ErrorCodes.InvalidRequest);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error)
        {
            if (cancellation != _searchCancellation || IsDisposed || Disposing) return;
            ShowSearchNotice(error is TimeoutException or OperationCanceledException
                ? "TIMEOUT" : ErrorCodes.InternalError);
            cancellation.Cancel();
        }
        finally
        {
            if (cancellation == _searchCancellation && !IsDisposed && !Disposing)
            {
                _searchCancellation = null;
                if (_state.SearchResult is null) _state.ClearSearch();
                UpdateSearchButton();
            }
        }
    }

    private void ShowSearchNotice(string? errorCode)
    {
        _resultCard.Visible = false;
        _searchNotice.Text = errorCode switch
        {
            null => "Đang tìm người dùng…",
            ErrorCodes.InvalidUid => "Nhập đúng 6 chữ số từ 0 đến 9.",
            ErrorCodes.InvalidReceiver => "Đây là UID của bạn.",
            ErrorCodes.UserNotFound => "Không tìm thấy người dùng có UID này.",
            ErrorCodes.InvalidRequest => "Kết quả không khớp. Hãy tìm lại.",
            "TIMEOUT" => "Hết thời gian chờ. Hãy thử lại.",
            _ => "Không thể tìm người dùng. Hãy thử lại."
        };
        _searchNotice.ForeColor = errorCode == null ? Color.MidnightBlue : Color.Firebrick;
        _searchNotice.Visible = true;
        _searchResultPanel.MinimumSize = new Size(0, LogicalToDeviceUnits(52));
        _searchResultPanel.Height = _searchResultPanel.MinimumSize.Height;
        _searchResultPanel.Visible = true;
    }

    private void ShowSearchResult(UserSearchResult result)
    {
        _searchNotice.Visible = false;
        _resultAvatar.Image = _avatars.GetAvatar(result.User.AvatarId);
        _resultName.Text = result.User.DisplayName;
        _resultUid.Text = $"UID {result.User.Uid}";
        _resultPresence.Text = result.IsOnline ? "Trực tuyến" : "Ngoại tuyến";
        _resultPresence.ForeColor = result.IsOnline ? Color.FromArgb(14, 114, 75) : Color.FromArgb(80, 95, 118);
        _resultCard.Visible = true;
        _searchResultPanel.MinimumSize = new Size(0, LogicalToDeviceUnits(92));
        _searchResultPanel.Height = _searchResultPanel.MinimumSize.Height;
        _searchResultPanel.Visible = true;
    }

    private void OpenSearchResult(object? sender, EventArgs e)
    {
        if (_connectionState != ConnectionState.Connected || _state.OpenSearchResult() is not { } contact)
            return;
        _uidInput.Clear();
        RefreshContacts(contact.User.UserId);
        _contactsPanel.ScrollControlIntoView(_contactItems[contact.User.UserId]);
        if (_messageInput.Enabled) _messageInput.Focus();
    }

    private void UpdateComposer()
    {
        string text = _messageInput.Text;
        bool connected = _connectionState == ConnectionState.Connected;
        bool canWrite = connected && _contactId.HasValue && _contactOnline;
        bool tooLong = text.Length > ProtocolConstants.MaxMessageLength;
        string? error = TextMessageSession.ValidationError(text);

        _messageInput.Enabled = canWrite;
        _emojiButton.Enabled = canWrite;
        if (!canWrite && _emojiMenu.Visible) _emojiMenu.Close();

        _lengthLabel.Text = $"{text.Length}/{ProtocolConstants.MaxMessageLength}";
        _lengthLabel.ForeColor = tooLong ? Color.Firebrick : _composerHint.ForeColor;
        _composerHint.Text = !connected ? _connectionStatus.Text
            : !_contactId.HasValue ? "Chưa chọn người nhận"
            : !_contactOnline ? "Người dùng đang ngoại tuyến"
            : text.Length == 0 ? "Enter để gửi   ·   Shift + Enter để xuống dòng"
            : error ?? "";

        _sendButton.Enabled = canWrite && (_messages is not null || SendRequested is not null)
            && error is null;
        _sendButton.BackColor = _sendButton.Enabled ? Color.FromArgb(64, 70, 180) : _emojiButton.BackColor;
        _sendButton.ForeColor = _sendButton.Enabled ? Color.White : _emojiButton.ForeColor;
    }

    private void MessageInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Enter) return;
        if (e.Modifiers == Keys.Shift)
        {
            e.SuppressKeyPress = true;
            _messageInput.SelectedText = Environment.NewLine;
            _messageInput.ScrollToCaret();
            return;
        }
        if (e.Modifiers != Keys.None) return;
        e.SuppressKeyPress = true;
        if (_sendButton.Enabled) SendMessage(sender, EventArgs.Empty);
    }

    private void SendMessage(object? sender, EventArgs e)
    {
        if (!_sendButton.Enabled || _contactId is not Guid id) return;
        if (_messages is null)
        {
            SendRequested?.Invoke(id, _messageInput.Text);
            return;
        }

        _pageEnd = null;
        if (!_messages.TrySend(id, _messageInput.Text))
        {
            _composerHint.Text = "Chưa thể gửi. Vui lòng kiểm tra liên hệ hoặc chờ phản hồi.";
            return;
        }
        _messageInput.Clear();
        _messageInput.Focus();
    }

    private void ShowEmojiPicker(object? sender, EventArgs e)
    {
        if (_emojiMenu.Items.Count == 0)
        {
            var picker = new EmojiPicker();
            // Panel Dock.Fill có thể trả về PreferredSize rất nhỏ khi nằm trong ToolStrip.
            // Giữ kích thước thiết kế của bảng emoji và điều chỉnh theo DPI của form.
            Size pickerSize = LogicalToDeviceUnits(picker.Size);
            picker.MinimumSize = pickerSize;
            var host = new ToolStripControlHost(picker)
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                Size = pickerSize
            };
            _emojiMenu.ClientSize = pickerSize + _emojiMenu.Padding.Size;
            _emojiMenu.Items.Add(host);

            picker.EmojiSelected += (_, emoji) =>
            {
                _emojiMenu.Close();
                if (_messageInput.Enabled)
                    EmojiPicker.InsertEmojiInto(_messageInput, emoji);
            };
        }

        _emojiMenu.Show(_emojiButton, new Point(_emojiButton.Width, 0),
            ToolStripDropDownDirection.AboveLeft);
    }

    private static void BindEmptyState(Panel panel, Label placeholder)
    {
        void UpdateVisibility(object? sender, ControlEventArgs e)
        {
            placeholder.Visible = panel.Controls.Count == 1;
        }

        panel.ControlAdded += UpdateVisibility;
        panel.ControlRemoved += UpdateVisibility;
    }

    private void CopyUid(object? sender, LinkLabelLinkClickedEventArgs e)
    {
        var uid = _state.CurrentUser?.Uid;
        if (string.IsNullOrEmpty(uid)) return;

        try
        {
            Clipboard.SetText(uid);
            _uidLink.Text = $"UID {uid}   (đã sao chép)";
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Chưa thể sao chép UID. Vui lòng thử lại.",
                "Sao chép UID", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

/// <summary>Điểm nối với dịch vụ của TV3. Mỗi yêu cầu dùng đúng một RequestId.</summary>
public interface IChatMessageService
{
    Task SendTextAsync(Guid requestId, ChatSendRequest request, CancellationToken cancellationToken);
    event Action<ChatMessage>? MessageReceived;
    event Action<Guid, ChatMessage>? MessageConfirmed;
    event Action<Guid, ErrorPayload>? MessageFailed;
    event Action<Guid, MessageStatus>? StatusChanged;
    event Action? Disconnected;
}

/// <summary>Trạng thái gửi cục bộ. Chỉ ACK mới được chuyển thành ChatMessage trong ClientState.</summary>
public sealed class TextMessageSession : IDisposable
{
    private readonly ClientState _state;
    private readonly IChatMessageService _service;
    private readonly SynchronizationContext? _ui;
    private readonly CancellationTokenSource _stop = new();
    private readonly List<OutgoingText> _outbox = new();
    private bool _disposed;

    public event Action<Guid>? Changed;
    public event Action? ConnectionLost;
    public IReadOnlyList<OutgoingText> Outbox { get; }

    public TextMessageSession(ClientState state, IChatMessageService service, SynchronizationContext? ui)
    {
        _state = state;
        _service = service;
        _ui = ui;
        Outbox = _outbox.AsReadOnly();
        service.MessageReceived += Receive;
        service.MessageConfirmed += Confirm;
        service.MessageFailed += Fail;
        service.StatusChanged += SetStatus;
        service.Disconnected += Disconnect;
    }

    public static string? ValidationError(string text)
    {
        if (text.Length > ProtocolConstants.MaxMessageLength)
            return $"Tin nhắn vượt quá {ProtocolConstants.MaxMessageLength} ký tự.";
        if (text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t')))
            return "Tin nhắn có ký tự điều khiển không hợp lệ.";
        for (int i = 0; i < text.Length; i++)
        {
            if (!char.IsSurrogate(text[i])) continue;
            if (!char.IsSurrogatePair(text, i)) return "Tin nhắn có ký tự Unicode không hợp lệ.";
            i++;
        }
        if (string.IsNullOrWhiteSpace(text)) return "Hãy nhập nội dung tin nhắn.";
        return null;
    }

    public bool TrySend(Guid receiverId, string content)
    {
        if (_disposed || _state.CurrentUser is null || ValidationError(content) != null
            || _state.FindConversation(receiverId)?.IsOnline != true) return false;

        // Không bỏ yêu cầu đang chờ để nhường chỗ cho yêu cầu mới.
        if (_outbox.Count == ProtocolConstants.ClientMessageCapacity)
        {
            int first = _outbox.FindIndex(item => item.Status != MessageStatus.Sending);
            if (first < 0) return false;
            _outbox.RemoveAt(first);
        }

        var item = new OutgoingText(Guid.NewGuid(), receiverId, content,
            DateTimeOffset.UtcNow, MessageStatus.Sending);
        _outbox.Add(item);
        Changed?.Invoke(receiverId);
        _ = WriteAsync(item, _stop.Token);
        return true;
    }

    private async Task WriteAsync(OutgoingText item, CancellationToken token)
    {
        try
        {
            var request = new ChatSendRequest { ReceiverId = item.ReceiverId, Content = item.Content };
            await _service.SendTextAsync(item.RequestId, request, token).ConfigureAwait(false);
            // Ghi xong chưa có nghĩa là Server đã ACK.
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            // Chỉ lỗi xác định trước khi ghi mới được coi là Failed.
            SetStatus(item.RequestId, error is ArgumentException or System.Text.Json.JsonException
                ? MessageStatus.Failed : MessageStatus.Unknown);
        }
    }

    // Dùng chung mốc timeout với giao thức. Giữ lại RequestId để nhận ACK đến muộn.
    public void CheckTimeouts(DateTimeOffset now)
    {
        HashSet<Guid>? changed = null;
        for (int i = 0; i < _outbox.Count; i++)
        {
            var item = _outbox[i];
            if (item.Status != MessageStatus.Sending
                || now - item.CreatedAt < ProtocolConstants.RequestResponseTimeout) continue;
            _outbox[i] = item with { Status = MessageStatus.Unknown };
            (changed ??= new()).Add(item.ReceiverId);
        }
        if (changed != null)
            foreach (var id in changed) Changed?.Invoke(id);
    }

    public void MarkDisconnected()
    {
        for (int i = 0; i < _outbox.Count; i++)
            if (_outbox[i].Status == MessageStatus.Sending)
                _outbox[i] = _outbox[i] with { Status = MessageStatus.Unknown };
    }

    private void Disconnect() => Dispatch(() =>
    {
        MarkDisconnected();
        ConnectionLost?.Invoke();
    });

    private void Receive(ChatMessage message) => Dispatch(() =>
    {
        if (_state.CurrentUser?.UserId == message.ReceiverId && _state.TryAddConfirmedMessage(message))
            Changed?.Invoke(message.SenderId);
    });

    private void Confirm(Guid requestId, ChatMessage message) => Dispatch(() =>
    {
        int index = _outbox.FindIndex(m => m.RequestId == requestId);
        if (index < 0) return;
        var item = _outbox[index];
        if (item.Status == MessageStatus.Failed || message.SenderId != _state.CurrentUser?.UserId
            || message.ReceiverId != item.ReceiverId || message.Content != item.Content
            || message.Kind != MessageKind.Text || message.MessageId == Guid.Empty || message.Sequence < 0)
            return;

        _outbox.RemoveAt(index);
        _state.TryAddConfirmedMessage(message);
        Changed?.Invoke(item.ReceiverId);
    });

    private void Fail(Guid id, ErrorPayload error) => Dispatch(() =>
        Update(id, error.Code == ErrorCodes.DeliveryUncertain ? MessageStatus.Unknown : MessageStatus.Failed,
            error.Code));

    private void SetStatus(Guid id, MessageStatus status) => Dispatch(() => Update(id, status));

    private void Update(Guid id, MessageStatus status, string? code = null)
    {
        // Bỏ qua Sent rời rạc. Phải có ACK chứa tin chuẩn mới thay bong bóng tạm.
        if (status is not (MessageStatus.Unknown or MessageStatus.Failed)) return;
        int index = _outbox.FindIndex(m => m.RequestId == id);
        if (index < 0 || _outbox[index].Status == MessageStatus.Failed) return;
        _outbox[index] = _outbox[index] with { Status = status, ErrorCode = code };
        Changed?.Invoke(_outbox[index].ReceiverId);
    }

    private void Dispatch(Action action)
    {
        void Apply() { if (!_disposed) action(); }
        if (_ui is null || _ui == SynchronizationContext.Current) Apply();
        else _ui.Post(_ => Apply(), null);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _service.MessageReceived -= Receive;
        _service.MessageConfirmed -= Confirm;
        _service.MessageFailed -= Fail;
        _service.StatusChanged -= SetStatus;
        _service.Disconnected -= Disconnect;
        _stop.Cancel();
        _stop.Dispose();
        _outbox.Clear();
    }
}

/// <summary>Dịch vụ của TV3 đối chiếu RequestId và chuyển phản hồi SEARCH_USER_RESULT hoặc ERROR.</summary>
public interface IUserSearchService
{
    Task<UserSearchReply> SearchAsync(Guid requestId, SearchUserRequest request, CancellationToken token);
}

public sealed record UserSearchReply(Guid RequestId, UserSearchResult? Result, string? ErrorCode = null);
