using System.Drawing.Drawing2D;
using Chat.Client.State;
using Chat.Shared.Models;
using Chat.Shared.Protocol;

namespace Chat.Client.Controls;

public sealed record OutgoingText(Guid RequestId, Guid ReceiverId, string Content,
    DateTimeOffset CreatedAt, MessageStatus Status, string? ErrorCode = null);

public partial class MessageBubble : UserControl
{
    private Rectangle _card;
    private bool _mine;
    private MessageStatus? _status;
    private bool _arranging;

    public MessageStatus? Status => _status;
    public bool IsOutgoing => _mine;

    public MessageBubble()
    {
        InitializeComponent();
        ResizeRedraw = true;
    }

    public void Bind(ChatMessage message, Guid currentUserId, Image avatar)
    {
        bool mine = message.SenderId == currentUserId;
        Display(mine ? "Bạn" : message.SenderName, message.Content, message.SentAt, avatar,
            mine ? MessageStatus.Sent : null, null);
    }

    public void BindOutgoing(OutgoingText item, Image avatar) =>
        Display("Bạn", item.Content, item.CreatedAt, avatar, item.Status, item.ErrorCode);

    private void Display(string author, string text, DateTimeOffset time, Image avatar,
        MessageStatus? status, string? error)
    {
        _status = status;
        _mine = status.HasValue;
        _avatar.Image = avatar; // AvatarService giữ quyền sở hữu ảnh.
        _sender.Text = author;
        _body.Text = text;
        string result = status switch
        {
            MessageStatus.Sending => "Đang gửi…",
            MessageStatus.Sent => "Đã gửi",
            MessageStatus.Failed when error == ErrorCodes.UserOffline => "Người nhận ngoại tuyến",
            MessageStatus.Failed => "Gửi thất bại",
            MessageStatus.Unknown => "Chưa rõ kết quả",
            _ => ""
        };
        _footer.Text = time.ToLocalTime().ToString("HH:mm") + (_mine ? $"   ·   {result}" : "");
        _sender.BackColor = _body.BackColor = _footer.BackColor =
            _mine ? Color.FromArgb(64, 70, 180) : Color.White;
        _sender.ForeColor = _mine ? Color.White : Color.FromArgb(58, 67, 163);
        _body.ForeColor = _mine ? Color.White : Color.FromArgb(30, 40, 68);
        _footer.ForeColor = status switch
        {
            MessageStatus.Failed => Color.FromArgb(255, 212, 203),
            MessageStatus.Unknown => Color.FromArgb(255, 235, 152),
            null => Color.FromArgb(80, 95, 118),
            _ => Color.FromArgb(228, 232, 255)
        };
        AccessibleName = $"{author}, {text}, {_footer.Text}";
        AccessibleDescription = status?.ToString() ?? "Tin nhận";
        ArrangeBubble();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (_body != null) ArrangeBubble();
    }

    private void ArrangeBubble()
    {
        if (_arranging || Width < 1) return;
        _arranging = true;
        try
        {
            int Px(int n) => LogicalToDeviceUnits(n);
            int avatar = Px(36), gap = Px(9), inset = Px(14);
            int max = Math.Max(1, Math.Min(Width * 74 / 100, Width - avatar - gap) - 2 * inset);
            int wanted = Math.Max(_sender.PreferredWidth, _footer.PreferredWidth);
            int w = Math.Min(max, Math.Max(Px(95), Math.Max(wanted, _body.PreferredWidth) + Px(4)));
            int h = _body.GetPreferredSize(new Size(w, 0)).Height + Px(3);
            int cardWidth = w + 2 * inset;
            int x = _mine ? Width - avatar - gap - cardWidth : avatar + gap;
            int y = Px(6);
            int nameHeight = _sender.PreferredHeight + Px(2);
            int footerHeight = _footer.GetPreferredSize(new Size(w, 0)).Height + Px(2);
            _avatar.SetBounds(_mine ? Width - avatar : 0, y, avatar, avatar);
            _sender.SetBounds(x + inset, y + Px(9), w, nameHeight);
            _body.SetBounds(x + inset, _sender.Bottom + Px(2), w, h);
            _footer.SetBounds(x + inset, _body.Bottom + Px(1), w, footerHeight);
            _card = new Rectangle(x, y, cardWidth, _footer.Bottom + Px(8) - y);
            Height = _card.Bottom + Px(6);
            Invalidate();
        }
        finally { _arranging = false; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_card.IsEmpty) return;
        using var path = new GraphicsPath();
        path.AddRoundedRectangle(_card, LogicalToDeviceUnits(new Size(14, 14)));
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(_body.BackColor);
        e.Graphics.FillPath(fill, path);
    }
}
