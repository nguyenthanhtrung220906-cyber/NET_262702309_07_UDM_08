#nullable enable

namespace Chat.Client.Forms;

partial class ProfileSetupForm
{
    private System.ComponentModel.IContainer? components = null;

    private Label lblTitle = null!;
    private Label lblSubtitle = null!;
    private Label lblUid = null!;
    private Label lblDisplayName = null!;
    private Label lblAvatar = null!;
    private Label lblPreview = null!;
    private Label lblStatus = null!;

    private TextBox txtUid = null!;
    private TextBox txtDisplayName = null!;

    private PictureBox picPreview = null!;
    private Chat.Client.Controls.AvatarPicker avatarPicker = null!;

    private Button btnConfirm = null!;
    private Button btnCancel = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null)
            components.Dispose();

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblTitle = new Label();
        lblSubtitle = new Label();
        lblUid = new Label();
        lblDisplayName = new Label();
        lblAvatar = new Label();
        lblPreview = new Label();
        lblStatus = new Label();

        txtUid = new TextBox();
        txtDisplayName = new TextBox();

        picPreview = new PictureBox();
        avatarPicker = new Chat.Client.Controls.AvatarPicker();

        btnConfirm = new Button();
        btnCancel = new Button();

        ((System.ComponentModel.ISupportInitialize)picPreview).BeginInit();
        SuspendLayout();

        // Form
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new System.Drawing.Size(800, 650);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = System.Drawing.Color.White;
        Text = "UDM_08 Chat - Thiết lập hồ sơ";

        // Title
        lblTitle.AutoSize = true;
        lblTitle.Font = new System.Drawing.Font(
            "Segoe UI", 22F, System.Drawing.FontStyle.Bold);
        lblTitle.ForeColor = System.Drawing.Color.FromArgb(35, 55, 85);
        lblTitle.Location = new System.Drawing.Point(190, 25);
        lblTitle.Text = "Thiết lập hồ sơ";

        // Subtitle
        lblSubtitle.AutoSize = true;
        lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F);
        lblSubtitle.ForeColor = System.Drawing.Color.Gray;
        lblSubtitle.Location = new System.Drawing.Point(190, 70);
        lblSubtitle.Text = "Hoàn thiện thông tin trước khi bắt đầu trò chuyện";

        // UID
        lblUid.AutoSize = true;
        lblUid.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblUid.Location = new System.Drawing.Point(70, 125);
        lblUid.Text = "UID";

        txtUid.Font = new System.Drawing.Font("Segoe UI", 10F);
        txtUid.Location = new System.Drawing.Point(70, 153);
        txtUid.Size = new System.Drawing.Size(300, 30);
        txtUid.ReadOnly = true;
        txtUid.BackColor = System.Drawing.Color.FromArgb(245, 245, 245);
        txtUid.TabIndex = 0;

        // Display name
        lblDisplayName.AutoSize = true;
        lblDisplayName.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblDisplayName.Location = new System.Drawing.Point(70, 205);
        lblDisplayName.Text = "Tên hiển thị";

        txtDisplayName.Font = new System.Drawing.Font("Segoe UI", 10F);
        txtDisplayName.Location = new System.Drawing.Point(70, 233);
        txtDisplayName.Size = new System.Drawing.Size(300, 30);
        txtDisplayName.MaxLength = 30;
        txtDisplayName.PlaceholderText = "Nhập tên hiển thị";
        txtDisplayName.TabIndex = 1;

        // Avatar section
        lblAvatar.AutoSize = true;
        lblAvatar.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblAvatar.Location = new System.Drawing.Point(70, 295);
        lblAvatar.Text = "Chọn ảnh đại diện";

        avatarPicker.Location = new System.Drawing.Point(70, 325);
        avatarPicker.Size = new System.Drawing.Size(420, 220);
        avatarPicker.TabIndex = 2;

        // Preview
        lblPreview.AutoSize = true;
        lblPreview.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblPreview.Location = new System.Drawing.Point(545, 295);
        lblPreview.Text = "Xem trước";

        picPreview.Location = new System.Drawing.Point(555, 335);
        picPreview.Size = new System.Drawing.Size(150, 150);
        picPreview.SizeMode = PictureBoxSizeMode.Zoom;
        picPreview.BorderStyle = BorderStyle.FixedSingle;
        picPreview.BackColor = System.Drawing.Color.FromArgb(245, 245, 245);

        // Status
        lblStatus.AutoSize = false;
        lblStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        lblStatus.ForeColor = System.Drawing.Color.Firebrick;
        lblStatus.Location = new System.Drawing.Point(70, 560);
        lblStatus.Size = new System.Drawing.Size(650, 25);
        lblStatus.Text = "";

        // Confirm button
        btnConfirm.Location = new System.Drawing.Point(390, 595);
        btnConfirm.Size = new System.Drawing.Size(160, 40);
        btnConfirm.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        btnConfirm.Text = "Xác nhận";
        btnConfirm.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
        btnConfirm.ForeColor = System.Drawing.Color.White;
        btnConfirm.FlatStyle = FlatStyle.Flat;
        btnConfirm.FlatAppearance.BorderSize = 0;
        btnConfirm.UseVisualStyleBackColor = false;
        btnConfirm.TabIndex = 3;

        // Cancel button
        btnCancel.Location = new System.Drawing.Point(565, 595);
        btnCancel.Size = new System.Drawing.Size(140, 40);
        btnCancel.Font = new System.Drawing.Font("Segoe UI", 10F);
        btnCancel.Text = "Hủy";
        btnCancel.TabIndex = 4;

        Controls.AddRange(new Control[]
        {
            lblTitle,
            lblSubtitle,
            lblUid,
            txtUid,
            lblDisplayName,
            txtDisplayName,
            lblAvatar,
            avatarPicker,
            lblPreview,
            picPreview,
            lblStatus,
            btnConfirm,
            btnCancel
        });

        AcceptButton = btnConfirm;
        CancelButton = btnCancel;

        ((System.ComponentModel.ISupportInitialize)picPreview).EndInit();

        ResumeLayout(false);
        PerformLayout();
    }
}