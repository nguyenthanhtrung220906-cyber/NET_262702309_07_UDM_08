using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Chat.Client.Networking;
using Chat.Client.Services;
using Chat.Client.State;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;
using Chat.Shared.Serialization;

namespace Chat.Client.Forms;

public partial class ProfileSetupForm : Form
{
    private readonly AvatarService _avatarService;
    private readonly ClientConnectionService? _connectionService;
    private readonly CancellationTokenSource _submitCts = new();

    private bool _isSubmitting;
    private bool _isDisposed;

    public int SelectedAvatarId => avatarPicker.SelectedAvatarId;

    public UserInfo? UpdatedUser { get; private set; }

    // Constructor dành cho Designer.
    public ProfileSetupForm()
    {
        InitializeComponent();

        _avatarService = new AvatarService();

        InitializeAvatarPicker();

        btnConfirm.Click += OnConfirmClick;
        btnCancel.Click += OnCancelClick;
        FormClosed += OnFormClosed;
    }

    // Constructor sử dụng khi đăng nhập yêu cầu thiết lập hồ sơ.
    public ProfileSetupForm(
        ClientConnectionService connectionService,
        UserInfo user) : this()
    {
        _connectionService = connectionService
            ?? throw new ArgumentNullException(nameof(connectionService));

        ArgumentNullException.ThrowIfNull(user);

        txtUid.Text = user.Uid;
        txtDisplayName.Text = user.DisplayName;
    }

    private void InitializeAvatarPicker()
    {
        avatarPicker.Initialize(_avatarService);
        avatarPicker.SelectedAvatarId = AvatarService.DefaultAvatarId;

        avatarPicker.AvatarSelected += OnAvatarSelected;

        UpdateAvatarPreview(avatarPicker.SelectedAvatarId);
    }

    private void OnAvatarSelected(object? sender, int avatarId)
    {
        UpdateAvatarPreview(avatarId);
    }

    private void UpdateAvatarPreview(int avatarId)
    {
        picPreview.Image = _avatarService.GetAvatar(avatarId);
    }

    private async void OnConfirmClick(object? sender, EventArgs e)
    {
        await SubmitProfileAsync();
    }

    private async Task SubmitProfileAsync()
    {
        if (_isSubmitting)
            return;

        if (_connectionService is null)
        {
            MessageBox.Show(
                this,
                "Chưa có kết nối máy chủ để thiết lập hồ sơ.",
                "Thông báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (!_connectionService.IsConnected)
        {
            ShowError("Kết nối đến máy chủ không còn hoạt động.");
            return;
        }

        if (!TryValidateProfile(out string displayName))
            return;

        int avatarId = SelectedAvatarId;

        if (!AvatarService.IsValidAvatarId(avatarId))
        {
            ShowError("Ảnh đại diện không hợp lệ. Vui lòng chọn lại.");
            return;
        }

        var request = new ProfileSetupRequest
        {
            DisplayName = displayName,
            AvatarId = avatarId
        };

        SetSubmitting(true);

        try
        {
            Packet response = await _connectionService.SetupProfileAsync(
                request,
                cancellationToken: _submitCts.Token);

            if (!string.Equals(
                    response.Type,
                    MessageType.ProfileOk,
                    StringComparison.Ordinal))
            {
                ShowError("Máy chủ không xác nhận thiết lập hồ sơ thành công.");
                return;
            }

            ProfileOkResponse? result =
                PacketSerializer.DeserializePayload<ProfileOkResponse>(response);

            if (result?.User is null)
            {
                ShowError("Phản hồi từ máy chủ không hợp lệ.");
                return;
            }

            if (_connectionService.State != ConnectionState.Connected)
            {
                ShowError("Kết nối chưa sẵn sàng để chuyển sang màn hình trò chuyện.");
                return;
            }

            UpdatedUser = result.User;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OperationCanceledException)
            when (_submitCts.IsCancellationRequested)
        {
            // Người dùng đóng form hoặc hủy thao tác.
        }
        catch (TimeoutException)
        {
            ShowError("Hết thời gian chờ phản hồi từ máy chủ.");
        }
        catch (InvalidOperationException ex)
        {
            ShowError(
                ex.Message.Contains("Profile setup failed", StringComparison.Ordinal)
                    ? "Máy chủ từ chối yêu cầu thiết lập hồ sơ. Vui lòng kiểm tra lại thông tin."
                    : ex.Message);
        }
        catch (Exception)
        {
            ShowError("Đã xảy ra lỗi khi thiết lập hồ sơ. Vui lòng thử lại.");
        }
        finally
        {
            if (!IsDisposed)
                SetSubmitting(false);
        }
    }

    private bool TryValidateProfile(out string displayName)
    {
        displayName = string.Empty;

        try
        {
            displayName = txtDisplayName.Text
                .Trim()
                .Normalize(NormalizationForm.FormC);
        }
        catch (ArgumentException)
        {
            ShowError("Tên hiển thị chứa ký tự Unicode không hợp lệ.");
            return false;
        }

        if (displayName.Length < ProtocolConstants.MinDisplayNameLength ||
            displayName.Length > ProtocolConstants.MaxDisplayNameLength)
        {
            ShowError(
                $"Tên hiển thị phải có từ " +
                $"{ProtocolConstants.MinDisplayNameLength} đến " +
                $"{ProtocolConstants.MaxDisplayNameLength} ký tự.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            ShowError("Tên hiển thị không được để trống.");
            return false;
        }

        return true;
    }

    private void SetSubmitting(bool submitting)
    {
        _isSubmitting = submitting;

        btnConfirm.Enabled = !submitting;
        btnCancel.Enabled = !submitting;
        txtDisplayName.Enabled = !submitting;
        avatarPicker.Enabled = !submitting;

        lblStatus.Text = submitting
            ? "Đang thiết lập hồ sơ..."
            : string.Empty;
    }

    private void OnCancelClick(object? sender, EventArgs e)
    {
        DialogResult = DialogResult.Cancel;
        Close();
    }

    private void ShowError(string message)
    {
        MessageBox.Show(
            this,
            message,
            "Thiết lập hồ sơ",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void OnFormClosed(object? sender, FormClosedEventArgs e)
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        if (!_submitCts.IsCancellationRequested)
            _submitCts.Cancel();

        avatarPicker.AvatarSelected -= OnAvatarSelected;

        picPreview.Image = null;

        _avatarService.Dispose();
        _submitCts.Dispose();
    }
}