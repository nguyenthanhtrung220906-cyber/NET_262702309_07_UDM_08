using System;
using System.Windows.Forms;

namespace Chat.Client.Forms;

public partial class LoginForm : Form
{
    public LoginForm()
    {
        InitializeComponent();

        btnLogin.Click += BtnLogin_Click;
        btnCancel.Click += BtnCancel_Click;

        lblStatus.Text = "Trạng thái kết nối: Chưa kết nối";
        SetLoginInProgress(false);
    }

    private void BtnLogin_Click(object? sender, EventArgs e)
    {
        string username = txtUsername.Text.Trim();
        string password = txtPassword.Text;

        // Kiểm tra username
        if (string.IsNullOrWhiteSpace(username))
        {
            ShowStatus("Vui lòng nhập username.");
            txtUsername.Focus();
            return;
        }

        // Kiểm tra mật khẩu
        if (string.IsNullOrWhiteSpace(password))
        {
            ShowStatus("Vui lòng nhập mật khẩu.");
            txtPassword.Focus();
            return;
        }

        // TV3 chưa triển khai ClientConnectionService.
        // Chưa thể gửi yêu cầu đăng nhập đến Server.
        ShowStatus("Chưa thể đăng nhập: dịch vụ kết nối chưa sẵn sàng.");
    }

    /// <summary>
    /// Khóa hoặc mở nút đăng nhập trong quá trình gửi yêu cầu.
    /// TV4 sẽ gọi phương thức này khi tích hợp dịch vụ của TV3.
    /// </summary>
    private void SetLoginInProgress(bool isInProgress)
    {
        btnLogin.Enabled = !isInProgress;
        btnCancel.Enabled = !isInProgress;

        txtUsername.Enabled = !isInProgress;
        txtPassword.Enabled = !isInProgress;

        if (isInProgress)
        {
            ShowStatus("Đang xử lý yêu cầu đăng nhập...");
        }
    }

    /// <summary>
    /// Hiển thị lỗi xác thực hoặc lỗi đăng nhập từ Server.
    /// </summary>
    private void HandleAuthenticationError(string errorMessage)
    {
        txtPassword.Clear();
        SetLoginInProgress(false);
        ShowStatus(string.IsNullOrWhiteSpace(errorMessage)
            ? "Đăng nhập thất bại."
            : errorMessage);

        txtPassword.Focus();
    }

    /// <summary>
    /// Xử lý giao diện khi nhận được kết quả xác thực thành công.
    /// </summary>
    private void HandleAuthenticationSuccess()
    {
        txtPassword.Clear();
        SetLoginInProgress(false);
        ShowStatus("Đăng nhập thành công.");
    }

    private void ShowStatus(string message)
    {
        lblStatus.Text = message;
    }

    private void BtnCancel_Click(object? sender, EventArgs e)
    {
        Close();
    }
}