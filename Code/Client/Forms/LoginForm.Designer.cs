namespace Chat.Client.Forms;
#nullable enable

partial class LoginForm
{
    private System.ComponentModel.IContainer? components = null;

    private Label lblTitle = null!;
    private Label lblSubtitle = null!;
    private Label lblUsername = null!;
    private Label lblPassword = null!;
    private Label lblStatus = null!;
    private TextBox txtUsername = null!;
    private TextBox txtPassword = null!;
    private Button btnLogin = null!;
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
        lblUsername = new Label();
        lblPassword = new Label();
        lblStatus = new Label();
        txtUsername = new TextBox();
        txtPassword = new TextBox();
        btnLogin = new Button();
        btnCancel = new Button();

        SuspendLayout();

        // Form
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new System.Drawing.Size(500, 430);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = System.Drawing.Color.White;
        Text = "UDM_08 Chat";

        // Title
        lblTitle.AutoSize = true;
        lblTitle.Font = new System.Drawing.Font(
            "Segoe UI", 23F, System.Drawing.FontStyle.Bold);
        lblTitle.ForeColor = System.Drawing.Color.FromArgb(35, 55, 85);
        lblTitle.Location = new System.Drawing.Point(125, 45);
        lblTitle.Text = "UDM_08 Chat";

        // Subtitle
        lblSubtitle.AutoSize = true;
        lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F);
        lblSubtitle.ForeColor = System.Drawing.Color.Gray;
        lblSubtitle.Location = new System.Drawing.Point(130, 100);
        lblSubtitle.Text = "Đăng nhập tài khoản được cấp";

        // Username
        lblUsername.AutoSize = true;
        lblUsername.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblUsername.Location = new System.Drawing.Point(75, 155);
        lblUsername.Text = "Username";

        txtUsername.Font = new System.Drawing.Font("Segoe UI", 10F);
        txtUsername.Location = new System.Drawing.Point(75, 183);
        txtUsername.Size = new System.Drawing.Size(350, 30);
        txtUsername.PlaceholderText = "Nhập username";
        txtUsername.MaxLength =
            Chat.Shared.Protocol.ProtocolConstants.MaxUsernameLength;
        txtUsername.TabIndex = 0;

        // Password
        lblPassword.AutoSize = true;
        lblPassword.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        lblPassword.Location = new System.Drawing.Point(75, 235);
        lblPassword.Text = "Mật khẩu";
        txtPassword.Font = new System.Drawing.Font("Segoe UI", 10F);
        txtPassword.Location = new System.Drawing.Point(75, 263);
        txtPassword.Size = new System.Drawing.Size(350, 30);
        txtPassword.UseSystemPasswordChar = true;
        txtPassword.PlaceholderText = "Nhập mật khẩu";
        txtPassword.MaxLength =
            Chat.Shared.Protocol.ProtocolConstants.MaxPasswordLength;
        txtPassword.TabIndex = 1;

        // Login button
        btnLogin.Location = new System.Drawing.Point(75, 320);
        btnLogin.Size = new System.Drawing.Size(165, 42);
        btnLogin.Font = new System.Drawing.Font(
            "Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        btnLogin.Text = "Đăng nhập";
        btnLogin.BackColor = System.Drawing.Color.FromArgb(37, 99, 235);
        btnLogin.ForeColor = System.Drawing.Color.White;
        btnLogin.FlatStyle = FlatStyle.Flat;
        btnLogin.FlatAppearance.BorderSize = 0;
        btnLogin.UseVisualStyleBackColor = false;
        btnLogin.TabIndex = 2;

        // Cancel button
        btnCancel.Location = new System.Drawing.Point(260, 320);
        btnCancel.Size = new System.Drawing.Size(165, 42);
        btnCancel.Font = new System.Drawing.Font("Segoe UI", 10F);
        btnCancel.Text = "Hủy";
        btnCancel.TabIndex = 3;

        // Connection status
        lblStatus.AutoSize = true;
        lblStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        lblStatus.ForeColor = System.Drawing.Color.Gray;
        lblStatus.Location = new System.Drawing.Point(75, 380);
        lblStatus.MaximumSize = new System.Drawing.Size(350, 0);
        lblStatus.Text = "Trạng thái kết nối: Chưa kết nối";

        Controls.AddRange(new Control[]
        {
            lblTitle, lblSubtitle,
            lblUsername, txtUsername,
            lblPassword, txtPassword,
            btnLogin, btnCancel, lblStatus
        });

        AcceptButton = btnLogin;
        CancelButton = null;

        ResumeLayout(false);
        PerformLayout();
    }
}