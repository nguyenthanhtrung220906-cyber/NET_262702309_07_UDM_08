using System.Runtime.InteropServices;
using Chat.Client.Services;
using Chat.Shared.Models;

namespace Chat.Client.Forms;

public partial class ChatForm : Form
{
    private readonly AvatarService _avatars = new();
    private string? _ownUid;

    public ChatForm()
    {
        InitializeComponent();
        BindEmptyState(_contactsPanel, _noContacts);
        BindEmptyState(_messagesPanel, _emptyConversation);
        _uidLink.LinkClicked += CopyUid;
        Disposed += (_, _) => _avatars.Dispose();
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
        _contactAvatar.Image = contact is null ? null : _avatars.GetAvatar(contact.AvatarId);
        _contactName.Text = contact?.DisplayName ?? "Trò chuyện riêng";
        _contactDetails.Text = contact is null
            ? "Chưa chọn liên hệ"
            : $"UID {contact.Uid}   •   {(isOnline ? "Trực tuyến" : "Ngoại tuyến")}";
        _emptyConversation.Text = contact is null
            ? "Chọn một liên hệ để bắt đầu trò chuyện."
            : "Chưa có tin nhắn trong cuộc trò chuyện này.";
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
