using Chat.Client.State;

namespace Chat.Client.Controls;

public partial class ContactItem : UserControl
{
    private Guid _userId;
    private bool _selected;
    private bool _hovered;

    public Guid UserId => _userId;
    public event Action<Guid>? ContactSelected;

    public ContactItem()
    {
        InitializeComponent();
        foreach (Control part in new Control[] { this, _layout, _avatar, _displayName, _uid, _status })
        {
            part.Click += (_, _) => PerformClick();
            part.MouseEnter += (_, _) => SetHover(true);
            part.MouseLeave += (_, _) => SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
        }
        GotFocus += (_, _) => UpdateColors();
        LostFocus += (_, _) => UpdateColors();
    }

    // AvatarService của ChatForm sở hữu ảnh dùng chung giữa nhiều liên hệ.
    public void Bind(ContactState contact, Image avatar, bool selected)
    {
        _userId = contact.User.UserId;
        _avatar.Image = avatar;
        _displayName.Text = contact.User.DisplayName;
        _uid.Text = $"UID {contact.User.Uid}";
        _status.Text = contact.IsOnline ? "Trực tuyến" : "Ngoại tuyến";
        _status.ForeColor = contact.IsOnline ? Color.FromArgb(14, 114, 75) : Color.FromArgb(80, 95, 118);
        AccessibleName = $"{_displayName.Text}, {_uid.Text}, {_status.Text}";
        SetSelected(selected);
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        UpdateColors();
    }

    public void PerformClick()
    {
        if (!Enabled || _userId == Guid.Empty) return;
        Focus();
        ContactSelected?.Invoke(_userId);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is not (Keys.Enter or Keys.Space))
            return base.ProcessCmdKey(ref msg, keyData);

        PerformClick();
        return true;
    }

    private void SetHover(bool hovered)
    {
        _hovered = hovered;
        UpdateColors();
    }

    private void UpdateColors()
    {
        _layout.BackColor = _selected ? Color.FromArgb(231, 232, 252)
            : _hovered || ContainsFocus ? Color.FromArgb(242, 244, 255) : Color.White;
        BackColor = _selected ? Color.FromArgb(64, 70, 180) : _layout.BackColor;
    }
}
