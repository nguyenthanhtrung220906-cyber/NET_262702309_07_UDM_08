namespace Chat.Client.Controls;

partial class ContactItem
{
    private TableLayoutPanel _layout = null!;
    private PictureBox _avatar = null!;
    private Label _displayName = null!;
    private Label _uid = null!;
    private Label _status = null!;

    private void InitializeComponent()
    {
        _layout = new TableLayoutPanel();
        _avatar = new PictureBox();
        _displayName = new Label();
        _uid = new Label();
        _status = new Label();
        ((System.ComponentModel.ISupportInitialize)_avatar).BeginInit();
        _layout.SuspendLayout();
        SuspendLayout();

        // Tên chiếm cả hàng trên. Hàng dưới luôn dành chỗ riêng cho UID và trạng thái.
        _layout.Name = "_layout";
        _layout.Dock = DockStyle.Fill;
        _layout.BackColor = Color.White;
        _layout.Padding = new Padding(10, 10, 12, 10);
        _layout.ColumnCount = 3;
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98F));
        _layout.RowCount = 2;
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _layout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _layout.Controls.Add(_avatar, 0, 0);
        _layout.SetRowSpan(_avatar, 2);
        _layout.Controls.Add(_displayName, 1, 0);
        _layout.SetColumnSpan(_displayName, 2);
        _layout.Controls.Add(_uid, 1, 1);
        _layout.Controls.Add(_status, 2, 1);

        _avatar.Name = "_avatar";
        _avatar.Dock = DockStyle.Fill;
        _avatar.Margin = new Padding(0, 6, 12, 6);
        _avatar.SizeMode = PictureBoxSizeMode.Zoom;
        _avatar.TabStop = false;

        _displayName.Name = "_displayName";
        _displayName.Dock = DockStyle.Fill;
        _displayName.Margin = Padding.Empty;
        _displayName.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _displayName.ForeColor = Color.FromArgb(30, 40, 68);
        _displayName.AutoEllipsis = true;
        _displayName.UseMnemonic = false;
        _displayName.TextAlign = ContentAlignment.MiddleLeft;

        _uid.Name = "_uid";
        _uid.Dock = DockStyle.Fill;
        _uid.Margin = Padding.Empty;
        _uid.ForeColor = Color.FromArgb(80, 95, 118);
        _uid.TextAlign = ContentAlignment.MiddleLeft;

        _status.Name = "_status";
        _status.Dock = DockStyle.Fill;
        _status.Margin = Padding.Empty;
        _status.TextAlign = ContentAlignment.MiddleRight;

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        AccessibleRole = AccessibleRole.ListItem;
        BackColor = Color.White;
        Controls.Add(_layout);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.5F);
        Margin = Padding.Empty;
        Name = "ContactItem";
        Padding = new Padding(4, 0, 0, 0);
        Size = new Size(300, 76);
        TabStop = true;
        ((System.ComponentModel.ISupportInitialize)_avatar).EndInit();
        _layout.ResumeLayout(false);
        ResumeLayout(false);
    }
}
