using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Chat.Client.Configuration;
using Chat.Client.Networking;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Forms;

public partial class LoginForm : Form
{
    private ClientConnectionService? _connectionService;
    private CancellationTokenSource? _loginCts;
    private bool _isLoginInProgress;
    private bool _closeRequested;
    private volatile Packet? _lastErrorPacket;

    public UserInfo? AuthenticatedUser { get; private set; }

    public bool ProfileRequired { get; private set; }

    public ClientConnectionService? ConnectionService => _connectionService;

    public LoginForm()
    {
        InitializeComponent();

        btnLogin.Click += BtnLogin_Click;
        btnCancel.Click += BtnCancel_Click;

        lblStatus.Text = "Trạng thái kết nối: Chưa kết nối";
        SetLoginInProgress(false);

        FormClosing += (_, e) =>
        {
            if (_isLoginInProgress)
            {
                e.Cancel = true;
                _closeRequested = true;
                _loginCts?.Cancel();
            }
        };

        FormClosed += async (_, _) =>
        {
            if (DialogResult != DialogResult.OK || AuthenticatedUser == null)
            {
                await DisposeConnectionServiceAsync();
            }
        };
    }

    private async void BtnLogin_Click(object? sender, EventArgs e)
    {
        if (_isLoginInProgress)
            return;

        string username = txtUsername.Text.Trim();
        string password = txtPassword.Text;

        if (string.IsNullOrWhiteSpace(username))
        {
            ShowStatus("Vui lòng nhập username.");
            txtUsername.Focus();
            return;
        }

        if (username.Length < ProtocolConstants.MinUsernameLength)
        {
            ShowStatus(
                $"Username phải có ít nhất {ProtocolConstants.MinUsernameLength} ký tự.");
            txtUsername.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            ShowStatus("Vui lòng nhập mật khẩu.");
            txtPassword.Focus();
            return;
        }

        if (password.Length < ProtocolConstants.MinPasswordLength)
        {
            ShowStatus(
                $"Mật khẩu phải có ít nhất {ProtocolConstants.MinPasswordLength} ký tự.");
            txtPassword.Focus();
            return;
        }

        _loginCts = new CancellationTokenSource();
        CancellationToken cancellationToken = _loginCts.Token;

        SetLoginInProgress(true);
        _lastErrorPacket = null;

        try
        {
            _connectionService = new ClientConnectionService();
            _connectionService.Dispatcher.ErrorReceived += OnErrorReceived;
            string configPath = Path.Combine(
                AppContext.BaseDirectory,
                "client.config.json");

            ClientConfig config = File.Exists(configPath)
                ? ClientConfig.LoadFromFile(configPath)
                : new ClientConfig();

            ShowStatus("Đang kết nối đến máy chủ...");

            await _connectionService.ConnectAsync(
                config,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            ShowStatus("Đang xác thực tài khoản...");

            Packet response = await _connectionService.LoginAsync(
                new LoginRequest
                {
                    Username = username,
                    Password = password
                },
                ProtocolConstants.LoginTimeout,
                cancellationToken);

            LoginOkResponse? loginResult =
                PacketSerializer.DeserializePayload<LoginOkResponse>(response);

            if (loginResult?.User == null)
            {
                throw new InvalidOperationException(
                    "Máy chủ trả về dữ liệu đăng nhập không hợp lệ.");
            }

            AuthenticatedUser = loginResult.User;
            ProfileRequired = loginResult.ProfileRequired;

            HandleAuthenticationSuccess();
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            await DisposeConnectionServiceAsync();

            ShowStatus("Đã hủy thao tác đăng nhập.");
        }
        catch (Exception ex)
        {
            string errorMessage = ex.Message;

            if (_lastErrorPacket != null)
            {
                try
                {
                    ErrorPayload? error =
                        PacketSerializer.DeserializePayload<ErrorPayload>(
                            _lastErrorPacket);

                    if (!string.IsNullOrWhiteSpace(error?.Message))
                        errorMessage = error.Message;
                }
                catch
                {
                    // Giữ thông báo lỗi mặc định nếu payload không hợp lệ.
                }
            }

            await DisposeConnectionServiceAsync();

            HandleAuthenticationError(errorMessage);
        }
        finally
        {
            _loginCts?.Dispose();
            _loginCts = null;

            if (!IsDisposed)
            {
                SetLoginInProgress(false);
            }

            if (_closeRequested && !IsDisposed)
            {
                BeginInvoke(new Action(Close));
            }
        }
    }

    private void OnErrorReceived(Packet packet)
    {
        _lastErrorPacket = packet;
    }

    private void SetLoginInProgress(bool isInProgress)
    {
        _isLoginInProgress = isInProgress;

        btnLogin.Enabled = !isInProgress;
        btnCancel.Enabled = true;

        txtUsername.Enabled = !isInProgress;
        txtPassword.Enabled = !isInProgress;

        if (isInProgress)
            ShowStatus("Đang xử lý yêu cầu đăng nhập...");
    }

    private void HandleAuthenticationError(string errorMessage)
    {
        AuthenticatedUser = null;
        ProfileRequired = false;
        txtPassword.Clear();

        ShowStatus(string.IsNullOrWhiteSpace(errorMessage)
            ? "Đăng nhập thất bại."
            : errorMessage);

        txtPassword.Focus();
    }

    private void HandleAuthenticationSuccess()
    {
        txtPassword.Clear();

        if (_connectionService != null)
        {
            _connectionService.Dispatcher.ErrorReceived -= OnErrorReceived;
        }

        ShowStatus(ProfileRequired
            ? "Đăng nhập thành công. Vui lòng thiết lập hồ sơ."
            : "Đăng nhập thành công.");

        DialogResult = DialogResult.OK;
    }

    private void ShowStatus(string message)
    {
        lblStatus.Text = message;
    }

    private async Task DisposeConnectionServiceAsync()
    {
        if (_connectionService == null)
            return;

        ClientConnectionService service = _connectionService;
        _connectionService = null;

        service.Dispatcher.ErrorReceived -= OnErrorReceived;

        await service.DisposeAsync();
    }

    private void BtnCancel_Click(object? sender, EventArgs e)
    {
        if (_isLoginInProgress)
        {
            _loginCts?.Cancel();
            ShowStatus("Đang hủy thao tác đăng nhập...");
            return;
        }

        Close();
    }
}