using System;
using System.Windows.Forms;
using Chat.Server.Configuration;
using Chat.Server.Networking;
using Chat.Server.State;

namespace Chat.Server.Forms;

public partial class ServerForm : Form
{
    private TcpServerService? _serverService;
    private bool _isClosingAfterStop;

    public ServerForm()
    {
        InitializeComponent();

        _btnStart.Click += BtnStart_Click;
        _btnStop.Click += BtnStop_Click;
        FormClosing += ServerForm_FormClosing;

        ApplyServerState(ServerState.Stopped);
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

            _serverService = new TcpServerService(config);
            AttachServerEvents(_serverService);

            await _serverService.StartAsync();
        }
        catch (Exception ex)
        {
            DetachServerEvents();
            _serverService = null;
            ApplyServerState(ServerState.Stopped);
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
            await _serverService.StopAsync();
        }
        catch (Exception ex)
        {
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
            ApplyServerState(ServerState.Stopped);
        }
    }

    private void AttachServerEvents(TcpServerService service)
    {
        service.StateChanged += ServerService_StateChanged;
    }

    private void DetachServerEvents()
    {
        if (_serverService is not null)
        {
            _serverService.StateChanged -= ServerService_StateChanged;
        }
    }

    private void ServerService_StateChanged(object? sender, ServerStateChangedEventArgs e)
    {
        RunOnUiThread(() => ApplyServerState(e.NewState));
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