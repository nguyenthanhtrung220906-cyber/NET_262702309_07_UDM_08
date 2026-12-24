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
