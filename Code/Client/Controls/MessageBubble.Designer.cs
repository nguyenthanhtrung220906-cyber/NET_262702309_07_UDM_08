namespace Chat.Client.Controls;

partial class MessageBubble
{
    private PictureBox _avatar = null!;
    private Label _sender = null!;
    private Label _body = null!;
    private Label _footer = null!;

    private void InitializeComponent()
    {
        _avatar = new PictureBox();
        _sender = new Label();
        _body = new Label();
        _footer = new Label();
        SuspendLayout();
        _avatar.Name = "messageAvatar";
        _avatar.SizeMode = PictureBoxSizeMode.Zoom;
        _avatar.TabStop = false;
        _sender.Name = "messageAuthor";
        _sender.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _sender.AutoEllipsis = true;
        _body.Name = "messageText";
        _body.Font = new Font("Segoe UI", 11F);
        _body.UseCompatibleTextRendering = true;
        _footer.Name = "messageTimeAndStatus";
        _footer.Font = new Font("Segoe UI", 9F);
        _footer.TextAlign = ContentAlignment.MiddleRight;
        foreach (var label in new[] { _sender, _body, _footer })
        {
            label.UseMnemonic = false;
            label.Margin = Padding.Empty;
        }

        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(245, 247, 252);
        Controls.AddRange([_avatar, _sender, _body, _footer]);
        DoubleBuffered = true;
        Margin = Padding.Empty;
        Name = "MessageBubble";
        Size = new Size(560, 100);
        TabStop = false;
        ResumeLayout(false);
    }
}
