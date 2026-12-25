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
    private readonly RichTextBox _history = new();
    private readonly Panel _historyNavigation = new();
    private readonly Button _older = new();
    private readonly Button _newer = new();
    private readonly Label _range = new();
    private readonly Font _historyCaption = new("Segoe UI", 9.5F, FontStyle.Bold);
    private int? _pageEnd;
    private Guid? _contactId;
    private bool _contactOnline;
    private ConnectionState _connectionState = ConnectionState.Disconnected;

    public long OnlineRevision => _state.OnlineRevision;

    // Các thao tác của form được chuyển cho bên quản lý phiên và dịch vụ mạng.
    public event Action? LogoutRequested;
    public event Action? LoginRequested;
    public event Action<string>? SearchRequested;
    public event Action<Guid, string>? SendRequested;

    public ChatForm()
    {
        InitializeComponent();
        _uiContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        BindEmptyState(_contactsPanel, _noContacts);
        InitializeHistory();
        _uidLink.LinkClicked += CopyUid;
        _uidInput.TextChanged += (_, _) =>
        {
            _searchResultPanel.Visible = false;
            UpdateSearchButton();
        };
        _searchButton.Click += (_, _) => SearchRequested?.Invoke(_uidInput.Text);
        _messageInput.TextChanged += (_, _) => UpdateComposer();
        _sendButton.Click += SendMessage;
        _emojiButton.Click += ShowEmojiPicker;
        _sessionButton.Click += HandleSessionClick;
        Load += (_, _) => SetConnectionState(_connectionState);
        Disposed += (_, _) =>
        {
            _state.EndSession();
            _historyCaption.Dispose();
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
        _state.EndSession();
        _state = next;
        _uidInput.Clear();
        _searchResultPanel.Visible = false;
        _messageInput.Clear();
        _replyPreview.Visible = false;
        RefreshContacts(null);
    }

    public void ApplyUserList(UserListPayload snapshot) => RunInSession(session =>
    {
        if (session.ApplyUserList(snapshot)) RefreshContacts(_contactId);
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
        // Chỉ vẽ một trang để không tạo hàng nghìn control cho lịch sử dài.
        _history.Name = "conversationHistory";
        _history.AccessibleName = "Lịch sử trò chuyện";
        _history.Dock = DockStyle.Fill;
        _history.ReadOnly = true;
        _history.DetectUrls = false;
        _history.BorderStyle = BorderStyle.None;
        _history.BackColor = _messagesPanel.BackColor;
        _history.ScrollBars = RichTextBoxScrollBars.Vertical;
        _history.Visible = false;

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
            _pageEnd = (_pageEnd ?? ActiveMessages.Count) - HistoryPageSize;
            ShowHistory();
        };
        _newer.Click += (_, _) =>
        {
            _pageEnd += HistoryPageSize;
            ShowHistory();
        };
        _historyNavigation.Controls.AddRange([_range, _older, _newer]);
        _messagesPanel.Controls.AddRange([_history, _historyNavigation]);
    }

    private void ShowHistory()
    {
        var messages = ActiveMessages;
        if (_pageEnd >= messages.Count || _pageEnd <= 0) _pageEnd = null;
        int end = _pageEnd ?? messages.Count;
        int start = Math.Max(0, end - HistoryPageSize);

        _emptyConversation.Visible = messages.Count == 0;
        _historyNavigation.Visible = messages.Count > HistoryPageSize;
        _older.Enabled = start > 0;
        _newer.Enabled = end < messages.Count;
        _range.Text = messages.Count > 0 ? $"Tin {start + 1}–{end} / {messages.Count}" : "";
        _history.Clear();
        _history.ClearUndo();
        _history.Visible = messages.Count > 0;

        for (int i = start; i < end; i++)
        {
            var message = messages[i];
            bool mine = message.SenderId == _state.CurrentUser!.UserId;
            string sender = mine ? "Bạn" : message.SenderName;
            _history.SelectionAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            _history.SelectionFont = _historyCaption;
            _history.SelectionColor = mine ? Color.FromArgb(64, 70, 180) : Color.FromArgb(14, 114, 75);
            _history.SelectedText = $"{sender}   ·   {message.SentAt.ToLocalTime():dd/MM HH:mm}\n";
            _history.SelectionFont = Font;
            _history.SelectionColor = ForeColor;
            _history.SelectedText = message.Content + "\n\n";
        }
        _history.ClearUndo();
        _history.SelectionStart = _history.TextLength;
        _history.ScrollToCaret();
    }

    public void SetConnectionState(ConnectionState state)
    {
        _connectionState = state;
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

        _uidInput.Enabled = connected;
        if (!connected) _searchResultPanel.Visible = false;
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

    private void UpdateSearchButton()
    {
        string uid = _uidInput.Text;
        _searchButton.Enabled = _connectionState == ConnectionState.Connected
            && SearchRequested is not null
            && uid.Length == ProtocolConstants.UidLength && uid.All(char.IsAsciiDigit);
    }

    private void UpdateComposer()
    {
        string text = _messageInput.Text;
        bool connected = _connectionState == ConnectionState.Connected;
        bool canWrite = connected && _contactId.HasValue && _contactOnline;
        bool tooLong = text.Length > ProtocolConstants.MaxMessageLength;
        bool invalidControl = text.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'));

        _messageInput.Enabled = canWrite;
        _emojiButton.Enabled = canWrite;
        if (!canWrite && _emojiMenu.Visible) _emojiMenu.Close();

        _lengthLabel.Text = $"{text.Length}/{ProtocolConstants.MaxMessageLength}";
        _lengthLabel.ForeColor = tooLong ? Color.Firebrick : _composerHint.ForeColor;
        _composerHint.Text = !connected ? _connectionStatus.Text
            : !_contactId.HasValue ? "Chưa chọn người nhận"
            : !_contactOnline ? "Người dùng đang ngoại tuyến"
            : tooLong ? $"Tin nhắn vượt quá {ProtocolConstants.MaxMessageLength} ký tự."
            : invalidControl ? "Tin nhắn có ký tự điều khiển không hợp lệ."
            : "";

        _sendButton.Enabled = canWrite && SendRequested is not null
            && !tooLong && !invalidControl && !string.IsNullOrWhiteSpace(text);
        _sendButton.BackColor = _sendButton.Enabled ? Color.FromArgb(64, 70, 180) : _emojiButton.BackColor;
        _sendButton.ForeColor = _sendButton.Enabled ? Color.White : _emojiButton.ForeColor;
    }

    private void SendMessage(object? sender, EventArgs e)
    {
        if (_sendButton.Enabled && _contactId is Guid recipientId)
            SendRequested?.Invoke(recipientId, _messageInput.Text);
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
