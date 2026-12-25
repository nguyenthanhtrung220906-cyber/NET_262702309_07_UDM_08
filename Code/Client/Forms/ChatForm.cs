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
        BindEmptyState(_messagesPanel, _emptyConversation);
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
            _emojiMenu.Dispose();
            _avatars.Dispose();
        };
    }

    public void SetCurrentUser(UserInfo user)
    {
        var session = new ClientState();
        session.StartSession(user);
        _state = session;
        _uidInput.Clear();
        RefreshContacts(null);

        _profileAvatar.Image = _avatars.GetAvatar(user.AvatarId);
        _profileName.Text = user.DisplayName;
        _uidLink.Text = $"UID {user.Uid}   (sao chép)";
        _uidLink.Enabled = true;
    }

    /// <summary>Nhận USER_LIST từ dịch vụ mạng hoặc dữ liệu thử.</summary>
    public void ApplyUserList(UserListPayload snapshot)
    {
        // Gói đang đợi trên luồng UI không được áp dụng sau khi đổi phiên.
        var session = _state;
        void Apply()
        {
            if (IsDisposed || Disposing || session != _state) return;
            if (session.ApplyUserList(snapshot)) RefreshContacts(_contactId);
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
        if (_contactId != contact?.UserId)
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
        UpdateComposer();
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
        if (_connectionState == ConnectionState.Connected)
            LogoutRequested?.Invoke();
        else if (_connectionState == ConnectionState.Disconnected)
            LoginRequested?.Invoke();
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
