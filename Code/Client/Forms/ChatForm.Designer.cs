namespace Chat.Client.Forms;

partial class ChatForm
{
    private TableLayoutPanel _mainLayout = null!;
    private TableLayoutPanel _sidebarLayout = null!;
    private TableLayoutPanel _conversationLayout = null!;
    private TableLayoutPanel _profileLayout = null!;
    private PictureBox _profileAvatar = null!;
    private Label _profileName = null!;
    private LinkLabel _uidLink = null!;

    private void InitializeComponent()
    {
        _mainLayout = new TableLayoutPanel();
        _sidebarLayout = new TableLayoutPanel();
        _conversationLayout = new TableLayoutPanel();
        _profileLayout = new TableLayoutPanel();
        _profileAvatar = new PictureBox();
        _profileName = new Label();
        _uidLink = new LinkLabel();
        ((System.ComponentModel.ISupportInitialize)_profileAvatar).BeginInit();
        _mainLayout.SuspendLayout();
        _sidebarLayout.SuspendLayout();
        _conversationLayout.SuspendLayout();
        _profileLayout.SuspendLayout();
        SuspendLayout();

        // _mainLayout
        _mainLayout.Dock = DockStyle.Fill;
        _mainLayout.Margin = new Padding(0);
        _mainLayout.BackColor = Color.FromArgb(222, 227, 239);
        _mainLayout.ColumnCount = 2;
        _mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 302F));
        _mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _mainLayout.RowCount = 1;
        _mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _mainLayout.Name = "_mainLayout";
        _mainLayout.TabIndex = 0;
        _mainLayout.Controls.Add(_sidebarLayout, 0, 0);
        _mainLayout.Controls.Add(_conversationLayout, 1, 0);

        // _sidebarLayout
        _sidebarLayout.Dock = DockStyle.Fill;
        _sidebarLayout.Margin = new Padding(0, 0, 1, 0);
        _sidebarLayout.BackColor = Color.White;
        _sidebarLayout.ColumnCount = 1;
        _sidebarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _sidebarLayout.RowCount = 6;
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 68F));
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _sidebarLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));
        _sidebarLayout.Name = "_sidebarLayout";
        _sidebarLayout.TabIndex = 0;
        _sidebarLayout.Controls.Add(_profileLayout, 0, 0);

        // _conversationLayout
        _conversationLayout.Dock = DockStyle.Fill;
        _conversationLayout.Margin = new Padding(0);
        _conversationLayout.BackColor = Color.FromArgb(245, 247, 252);
        _conversationLayout.ColumnCount = 1;
        _conversationLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _conversationLayout.RowCount = 4;
        _conversationLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));
        _conversationLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _conversationLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _conversationLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 126F));
        _conversationLayout.Name = "_conversationLayout";
        _conversationLayout.TabIndex = 1;

        // _profileLayout
        _profileLayout.Dock = DockStyle.Fill;
        _profileLayout.Margin = new Padding(0);
        _profileLayout.BackColor = Color.FromArgb(40, 46, 108);
        _profileLayout.ColumnCount = 2;
        _profileLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62F));
        _profileLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _profileLayout.RowCount = 2;
        _profileLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _profileLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _profileLayout.Padding = new Padding(16, 14, 14, 14);
        _profileLayout.Name = "_profileLayout";
        _profileLayout.TabIndex = 0;
        _profileLayout.Controls.Add(_profileAvatar, 0, 0);
        _profileLayout.SetRowSpan(_profileAvatar, 2);
        _profileLayout.Controls.Add(_profileName, 1, 0);
        _profileLayout.Controls.Add(_uidLink, 1, 1);

        // _profileAvatar
        _profileAvatar.Dock = DockStyle.Fill;
        _profileAvatar.Margin = new Padding(0, 7, 12, 7);
        _profileAvatar.SizeMode = PictureBoxSizeMode.Zoom;
        _profileAvatar.TabStop = false;
        _profileAvatar.Name = "_profileAvatar";
        _profileAvatar.TabIndex = 0;

        // _profileName
        _profileName.Dock = DockStyle.Fill;
        _profileName.Margin = new Padding(0);
        _profileName.AutoEllipsis = true;
        _profileName.ForeColor = Color.White;
        _profileName.Text = "Tài khoản";
        _profileName.TextAlign = ContentAlignment.BottomLeft;
        _profileName.UseMnemonic = false;
        _profileName.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _profileName.Name = "_profileName";
        _profileName.TabIndex = 1;

        // _uidLink
        _uidLink.Dock = DockStyle.Fill;
        _uidLink.Margin = new Padding(0);
        _uidLink.AutoEllipsis = true;
        _uidLink.ForeColor = Color.FromArgb(218, 226, 255);
        _uidLink.Text = "Chưa có UID";
        _uidLink.TextAlign = ContentAlignment.MiddleLeft;
        _uidLink.UseMnemonic = false;
        _uidLink.AccessibleDescription = "Bấm để sao chép UID của bạn";
        _uidLink.DisabledLinkColor = Color.FromArgb(218, 226, 255);
        _uidLink.Enabled = false;
        _uidLink.LinkColor = Color.FromArgb(218, 226, 255);
        _uidLink.ActiveLinkColor = Color.White;
        _uidLink.LinkBehavior = LinkBehavior.HoverUnderline;
        _uidLink.Name = "_uidLink";
        _uidLink.TabIndex = 2;

        // ChatForm
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.White;
        ClientSize = new Size(1060, 680);
        Controls.Add(_mainLayout);
        Font = new Font("Segoe UI", 10F);
        ForeColor = Color.FromArgb(30, 40, 68);
        MinimumSize = new Size(860, 540);
        Name = "ChatForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Trò chuyện - UDM_08";

        ((System.ComponentModel.ISupportInitialize)_profileAvatar).EndInit();
        _profileLayout.ResumeLayout(false);
        _conversationLayout.ResumeLayout(false);
        _sidebarLayout.ResumeLayout(false);
        _mainLayout.ResumeLayout(false);
        ResumeLayout(false);
    }
}
