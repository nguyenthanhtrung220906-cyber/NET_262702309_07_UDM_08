using System.Runtime.InteropServices;
using Chat.Client.Controls;
using Chat.Client.Services;
using Chat.Client.State;
using Chat.Shared.Models;
using Chat.Shared.Protocol;

namespace Chat.Client.Forms;

public partial class ChatForm : Form
{
    private readonly AvatarService _avatars = new();
    private readonly ToolStripDropDown _emojiMenu = new() { AutoSize = false };
    private string? _ownUid;
    private Guid? _contactId;
    private bool _contactOnline;
    private ConnectionState _connectionState = ConnectionState.Disconnected;

    // Các thao tác của form được chuyển cho bên quản lý phiên và dịch vụ mạng.
    public event Action? LogoutRequested;
    public event Action? LoginRequested;
    public event Action<string>? SearchRequested;
    public event Action<Guid, string>? SendRequested;

    public ChatForm()
    {
        InitializeComponent();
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
        _profileAvatar.Image = _avatars.GetAvatar(user.AvatarId);
        _profileName.Text = user.DisplayName;
        _ownUid = user.Uid;
        _uidLink.Text = $"UID {_ownUid}   (sao chép)";
        _uidLink.Enabled = true;
    }

    public void SetActiveContact(UserInfo? contact, bool isOnline)
    {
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
            _ => _ownUid is null ? "Chưa kết nối" : "Mất kết nối"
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
        if (string.IsNullOrEmpty(_ownUid)) return;

        try
        {
            Clipboard.SetText(_ownUid);
            _uidLink.Text = $"UID {_ownUid}   (đã sao chép)";
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "Chưa thể sao chép UID. Vui lòng thử lại.",
                "Sao chép UID", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
