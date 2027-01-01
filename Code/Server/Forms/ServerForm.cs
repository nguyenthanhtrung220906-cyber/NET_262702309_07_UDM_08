using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Chat.Server.Configuration;
using Chat.Server.Networking;
using Chat.Server.State;

namespace Chat.Server.Forms;

public partial class ServerForm : Form
{
    private const int MaxLogLines = 200;

    private TcpServerService? _serverService;
    private bool _isClosingAfterStop;

    private readonly Dictionary<Guid, DataGridViewRow> _userRows = new();
    private int _errorCount;

    public ServerForm()
    {
        InitializeComponent();

        _btnStart.Click += BtnStart_Click;
        _btnStop.Click += BtnStop_Click;
        FormClosing += ServerForm_FormClosing;

        ApplyServerState(ServerState.Stopped);
        UpdateStatisticsDisplay();
        AppendLog("Server Manager đã sẵn sàng.");
    }

    private async void BtnStart_Click(object? sender, EventArgs e)
    {
        try
        {
            var config = new ServerConfig
            {
                BindAddress = _txtBindAddress.Text.Trim(),
                Port = (int)_numPort.Value,
                MaxConnections = (int)_numMaxConnections.Value
            };
            config.Validate();

            DetachServerEvents();
            ResetMonitoringData();

            _serverService = new TcpServerService(config);
            AttachServerEvents(_serverService);

            AppendLog($"Đang khởi động Server tại {config.BindAddress}:{config.Port} (tối đa {config.MaxConnections} kết nối)...");
            await _serverService.StartAsync();
        }
        catch (Exception ex)
        {
            DetachServerEvents();
            _serverService = null;
            ApplyServerState(ServerState.Stopped);
            AppendLog($"[ERROR] Không thể khởi động Server: {ex.Message}");
            MessageBox.Show(
                this,
                $"Không thể khởi động Server: {ex.Message}",
                "Lỗi khởi động",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private async void BtnStop_Click(object? sender, EventArgs e)
    {
        await StopServerSafelyAsync();
    }

    private async void ServerForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_isClosingAfterStop || _serverService is null || _serverService.State == ServerState.Stopped)
            return;

        e.Cancel = true;
        await StopServerSafelyAsync();
        _isClosingAfterStop = true;
        Close();
    }

    private async System.Threading.Tasks.Task StopServerSafelyAsync()
    {
        if (_serverService is null)
            return;

        try
        {
            AppendLog("Đang dừng Server...");
            await _serverService.StopAsync();
        }
        catch (Exception ex)
        {
            AppendLog($"[ERROR] Lỗi khi dừng Server: {ex.Message}");
            MessageBox.Show(
                this,
                $"Lỗi khi dừng Server: {ex.Message}",
                "Lỗi dừng Server",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            DetachServerEvents();
            _serverService = null;
            ClearConnectedUsers();
            ApplyServerState(ServerState.Stopped);
        }
    }

    private void AttachServerEvents(TcpServerService service)
    {
        service.StateChanged += ServerService_StateChanged;
        service.ClientAccepted += ServerService_ClientAccepted;
        service.ClientDisconnected += ServerService_ClientDisconnected;
        service.ClientRejected += ServerService_ClientRejected;
        service.ClientFaulted += ServerService_ClientFaulted;
        service.AcceptLoopFaulted += ServerService_AcceptLoopFaulted;
    }

    private void DetachServerEvents()
    {
        if (_serverService is null)
            return;

        _serverService.StateChanged -= ServerService_StateChanged;
        _serverService.ClientAccepted -= ServerService_ClientAccepted;
        _serverService.ClientDisconnected -= ServerService_ClientDisconnected;
        _serverService.ClientRejected -= ServerService_ClientRejected;
        _serverService.ClientFaulted -= ServerService_ClientFaulted;
        _serverService.AcceptLoopFaulted -= ServerService_AcceptLoopFaulted;
    }

    private void ServerService_StateChanged(object? sender, ServerStateChangedEventArgs e)
    {
        RunOnUiThread(() =>
        {
            ApplyServerState(e.NewState);
            AppendLog($"Trạng thái Server: {e.OldState} -> {e.NewState}");
        });
    }

    private void ServerService_ClientAccepted(object? sender, ClientConnectionEventArgs e)
    {
        RunOnUiThread(() =>
        {
            if (_userRows.ContainsKey(e.ConnectionId))
                return;

            string endpoint = e.RemoteEndPoint?.ToString() ?? "Unknown";
            int rowIndex = _dgvConnectedUsers.Rows.Add("—", "Chưa xác thực", endpoint, "Connected");
            _userRows[e.ConnectionId] = _dgvConnectedUsers.Rows[rowIndex];
            UpdateStatisticsDisplay();
            AppendLog($"Client kết nối: {endpoint} ({e.ConnectionId:N})");
        });
    }

    private void ServerService_ClientDisconnected(object? sender, ClientConnectionEventArgs e)
    {
        RunOnUiThread(() =>
        {
            if (_userRows.Remove(e.ConnectionId, out DataGridViewRow? row))
            {
                _dgvConnectedUsers.Rows.Remove(row);
            }
            UpdateStatisticsDisplay();
            string endpoint = e.RemoteEndPoint?.ToString() ?? "Unknown";
            AppendLog($"Client ngắt kết nối: {endpoint} ({e.ConnectionId:N})");
        });
    }

    private void ServerService_ClientRejected(object? sender, ClientRejectedEventArgs e)
    {
        RunOnUiThread(() =>
        {
            _errorCount++;
            UpdateStatisticsDisplay();
            string endpoint = e.RemoteEndPoint?.ToString() ?? "Unknown";
            AppendLog($"[WARN] Từ chối kết nối {endpoint}: {e.Reason}");
        });
    }

    private void ServerService_ClientFaulted(object? sender, ClientFaultedEventArgs e)
    {
        RunOnUiThread(() =>
        {
            _errorCount++;
            UpdateStatisticsDisplay();
            string endpoint = e.RemoteEndPoint?.ToString() ?? "Unknown";
            AppendLog($"[ERROR] Lỗi phiên {endpoint}: {e.Exception.Message}");
        });
    }

    private void ServerService_AcceptLoopFaulted(object? sender, ServerFaultedEventArgs e)
    {
        RunOnUiThread(() =>
        {
            _errorCount++;
            UpdateStatisticsDisplay();
            AppendLog($"[ERROR] Lỗi AcceptLoop: {e.Exception.Message}");
        });
    }

    private void ResetMonitoringData()
    {
        _errorCount = 0;
        ClearConnectedUsers();
        UpdateStatisticsDisplay();
    }

    private void ClearConnectedUsers()
    {
        _userRows.Clear();
        _dgvConnectedUsers.Rows.Clear();
        UpdateStatisticsDisplay();
    }

    private void UpdateStatisticsDisplay()
    {
        _lblOnlineValue.Text = _userRows.Count.ToString();
        _lblErrorsValue.Text = _errorCount.ToString();
    }

    private void AppendLog(string message)
    {
        if (IsDisposed)
            return;

        string timestamp = DateTime.Now.ToString("HH:mm:ss");
        _lstLogs.Items.Add($"[{timestamp}] {message}");

        while (_lstLogs.Items.Count > MaxLogLines)
        {
            _lstLogs.Items.RemoveAt(0);
        }

        _lstLogs.TopIndex = Math.Max(0, _lstLogs.Items.Count - 1);
    }

    private void ApplyServerState(ServerState state)
    {
        _lblStatus.Text = state.ToString();
        _lblStatus.ForeColor = state switch
        {
            ServerState.Running => System.Drawing.Color.ForestGreen,
            ServerState.Starting or ServerState.Stopping => System.Drawing.Color.DarkOrange,
            _ => System.Drawing.Color.DimGray
        };

        bool isStopped = state == ServerState.Stopped;
        bool isRunning = state == ServerState.Running;

        _txtBindAddress.Enabled = isStopped;
        _numPort.Enabled = isStopped;
        _numMaxConnections.Enabled = isStopped;
        _btnStart.Enabled = isStopped;
        _btnStop.Enabled = isRunning;
    }

    private void RunOnUiThread(Action action)
    {
        if (IsDisposed)
            return;

        if (InvokeRequired)
        {
            BeginInvoke(action);
            return;
        }

        action();
    }
}