#nullable enable
namespace Chat.Server.Forms;

partial class ServerForm
{
    private System.ComponentModel.IContainer? components = null;

    private System.Windows.Forms.Label _lblTitle = null!;
    private System.Windows.Forms.Label _lblStatus = null!;
    private System.Windows.Forms.GroupBox _grpConfig = null!;
    private System.Windows.Forms.Label _lblBindAddress = null!;
    private System.Windows.Forms.TextBox _txtBindAddress = null!;
    private System.Windows.Forms.Label _lblPort = null!;
    private System.Windows.Forms.NumericUpDown _numPort = null!;
    private System.Windows.Forms.Label _lblMaxConnections = null!;
    private System.Windows.Forms.NumericUpDown _numMaxConnections = null!;
    private System.Windows.Forms.Button _btnStart = null!;
    private System.Windows.Forms.Button _btnStop = null!;

    private System.Windows.Forms.TableLayoutPanel _tblStats = null!;
    private System.Windows.Forms.Label _lblAccountsCaption = null!;
    private System.Windows.Forms.Label _lblAccountsValue = null!;
    private System.Windows.Forms.Label _lblOnlineCaption = null!;
    private System.Windows.Forms.Label _lblOnlineValue = null!;
    private System.Windows.Forms.Label _lblMessagesCaption = null!;
    private System.Windows.Forms.Label _lblMessagesValue = null!;
    private System.Windows.Forms.Label _lblErrorsCaption = null!;
    private System.Windows.Forms.Label _lblErrorsValue = null!;

    private System.Windows.Forms.GroupBox _grpUsers = null!;
    private System.Windows.Forms.DataGridView _dgvConnectedUsers = null!;
    private System.Windows.Forms.DataGridViewTextBoxColumn _colUid = null!;
    private System.Windows.Forms.DataGridViewTextBoxColumn _colDisplayName = null!;
    private System.Windows.Forms.DataGridViewTextBoxColumn _colEndpoint = null!;
    private System.Windows.Forms.DataGridViewTextBoxColumn _colSessionState = null!;

    private System.Windows.Forms.GroupBox _grpLogs = null!;
    private System.Windows.Forms.ListBox _lstLogs = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        _lblTitle = new System.Windows.Forms.Label();
        _lblStatus = new System.Windows.Forms.Label();
        _grpConfig = new System.Windows.Forms.GroupBox();
        _lblBindAddress = new System.Windows.Forms.Label();
        _txtBindAddress = new System.Windows.Forms.TextBox();
        _lblPort = new System.Windows.Forms.Label();
        _numPort = new System.Windows.Forms.NumericUpDown();
        _lblMaxConnections = new System.Windows.Forms.Label();
        _numMaxConnections = new System.Windows.Forms.NumericUpDown();
        _btnStart = new System.Windows.Forms.Button();
        _btnStop = new System.Windows.Forms.Button();
        _tblStats = new System.Windows.Forms.TableLayoutPanel();
        _lblAccountsCaption = new System.Windows.Forms.Label();
        _lblAccountsValue = new System.Windows.Forms.Label();
        _lblOnlineCaption = new System.Windows.Forms.Label();
        _lblOnlineValue = new System.Windows.Forms.Label();
        _lblMessagesCaption = new System.Windows.Forms.Label();
        _lblMessagesValue = new System.Windows.Forms.Label();
        _lblErrorsCaption = new System.Windows.Forms.Label();
        _lblErrorsValue = new System.Windows.Forms.Label();
        _grpUsers = new System.Windows.Forms.GroupBox();
        _dgvConnectedUsers = new System.Windows.Forms.DataGridView();
        _colUid = new System.Windows.Forms.DataGridViewTextBoxColumn();
        _colDisplayName = new System.Windows.Forms.DataGridViewTextBoxColumn();
        _colEndpoint = new System.Windows.Forms.DataGridViewTextBoxColumn();
        _colSessionState = new System.Windows.Forms.DataGridViewTextBoxColumn();
        _grpLogs = new System.Windows.Forms.GroupBox();
        _lstLogs = new System.Windows.Forms.ListBox();

        _grpConfig.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)_numPort).BeginInit();
        ((System.ComponentModel.ISupportInitialize)_numMaxConnections).BeginInit();
        _tblStats.SuspendLayout();
        _grpUsers.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)_dgvConnectedUsers).BeginInit();
        _grpLogs.SuspendLayout();
        SuspendLayout();

        // _lblTitle
        _lblTitle.AutoSize = true;
        _lblTitle.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
        _lblTitle.Location = new System.Drawing.Point(16, 12);
        _lblTitle.Name = "_lblTitle";
        _lblTitle.Size = new System.Drawing.Size(235, 25);
        _lblTitle.Text = "UDM_08 Server Manager";

        // _lblStatus
        _lblStatus.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
        _lblStatus.AutoSize = false;
        _lblStatus.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold);
        _lblStatus.ForeColor = System.Drawing.Color.DimGray;
        _lblStatus.Location = new System.Drawing.Point(620, 14);
        _lblStatus.Name = "_lblStatus";
        _lblStatus.Size = new System.Drawing.Size(164, 24);
        _lblStatus.Text = "Stopped";
        _lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleRight;

        // _grpConfig
        _grpConfig.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
        _grpConfig.Controls.Add(_lblBindAddress);
        _grpConfig.Controls.Add(_txtBindAddress);
        _grpConfig.Controls.Add(_lblPort);
        _grpConfig.Controls.Add(_numPort);
        _grpConfig.Controls.Add(_lblMaxConnections);
        _grpConfig.Controls.Add(_numMaxConnections);
        _grpConfig.Controls.Add(_btnStart);
        _grpConfig.Controls.Add(_btnStop);
        _grpConfig.Location = new System.Drawing.Point(16, 48);
        _grpConfig.Name = "_grpConfig";
        _grpConfig.Size = new System.Drawing.Size(768, 86);
        _grpConfig.TabStop = false;
        _grpConfig.Text = "Cấu hình Server";

        _lblBindAddress.AutoSize = true;
        _lblBindAddress.Location = new System.Drawing.Point(14, 24);
        _lblBindAddress.Text = "Bind Address";

        _txtBindAddress.Location = new System.Drawing.Point(14, 44);
        _txtBindAddress.Name = "_txtBindAddress";
        _txtBindAddress.Size = new System.Drawing.Size(180, 23);
        _txtBindAddress.Text = "127.0.0.1";

        _lblPort.AutoSize = true;
        _lblPort.Location = new System.Drawing.Point(214, 24);
        _lblPort.Text = "Port";

        _numPort.Location = new System.Drawing.Point(214, 44);
        _numPort.Maximum = 65535;
        _numPort.Minimum = 1;
        _numPort.Name = "_numPort";
        _numPort.Size = new System.Drawing.Size(110, 23);
        _numPort.Value = 5000;

        _lblMaxConnections.AutoSize = true;
        _lblMaxConnections.Location = new System.Drawing.Point(344, 24);
        _lblMaxConnections.Text = "Max Connections (2–32)";

        _numMaxConnections.Location = new System.Drawing.Point(344, 44);
        _numMaxConnections.Maximum = 32;
        _numMaxConnections.Minimum = 2;
        _numMaxConnections.Name = "_numMaxConnections";
        _numMaxConnections.Size = new System.Drawing.Size(110, 23);
        _numMaxConnections.Value = 32;

        _btnStart.BackColor = System.Drawing.Color.FromArgb(220, 245, 220);
        _btnStart.Location = new System.Drawing.Point(500, 38);
        _btnStart.Name = "_btnStart";
        _btnStart.Size = new System.Drawing.Size(118, 32);
        _btnStart.Text = "Start";
        _btnStart.UseVisualStyleBackColor = false;

        _btnStop.Enabled = false;
        _btnStop.Location = new System.Drawing.Point(632, 38);
        _btnStop.Name = "_btnStop";
        _btnStop.Size = new System.Drawing.Size(118, 32);
        _btnStop.Text = "Stop";
        _btnStop.UseVisualStyleBackColor = true;

        // _tblStats
        _tblStats.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
        _tblStats.ColumnCount = 4;
        _tblStats.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
        _tblStats.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
        _tblStats.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
        _tblStats.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
        _tblStats.Controls.Add(_lblAccountsCaption, 0, 0);
        _tblStats.Controls.Add(_lblOnlineCaption, 1, 0);
        _tblStats.Controls.Add(_lblMessagesCaption, 2, 0);
        _tblStats.Controls.Add(_lblErrorsCaption, 3, 0);
        _tblStats.Controls.Add(_lblAccountsValue, 0, 1);
        _tblStats.Controls.Add(_lblOnlineValue, 1, 1);
        _tblStats.Controls.Add(_lblMessagesValue, 2, 1);
        _tblStats.Controls.Add(_lblErrorsValue, 3, 1);
        _tblStats.Location = new System.Drawing.Point(16, 146);
        _tblStats.Name = "_tblStats";
        _tblStats.RowCount = 2;
        _tblStats.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 22F));
        _tblStats.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32F));
        _tblStats.Size = new System.Drawing.Size(768, 56);

        _lblAccountsCaption.AutoSize = true;
        _lblAccountsCaption.ForeColor = System.Drawing.Color.DimGray;
        _lblAccountsCaption.Text = "Accounts";

        _lblOnlineCaption.AutoSize = true;
        _lblOnlineCaption.ForeColor = System.Drawing.Color.DimGray;
        _lblOnlineCaption.Text = "Online";

        _lblMessagesCaption.AutoSize = true;
        _lblMessagesCaption.ForeColor = System.Drawing.Color.DimGray;
        _lblMessagesCaption.Text = "Messages";

        _lblErrorsCaption.AutoSize = true;
        _lblErrorsCaption.ForeColor = System.Drawing.Color.DimGray;
        _lblErrorsCaption.Text = "Errors";

        _lblAccountsValue.AutoSize = true;
        _lblAccountsValue.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
        _lblAccountsValue.Text = "0";

        _lblOnlineValue.AutoSize = true;
        _lblOnlineValue.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
        _lblOnlineValue.Text = "0";

        _lblMessagesValue.AutoSize = true;
        _lblMessagesValue.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
        _lblMessagesValue.Text = "0";

        _lblErrorsValue.AutoSize = true;
        _lblErrorsValue.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
        _lblErrorsValue.Text = "0";

        // _grpUsers
        _grpUsers.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
        _grpUsers.Controls.Add(_dgvConnectedUsers);
        _grpUsers.Location = new System.Drawing.Point(16, 212);
        _grpUsers.Name = "_grpUsers";
        _grpUsers.Size = new System.Drawing.Size(768, 190);
        _grpUsers.TabStop = false;
        _grpUsers.Text = "Connected Users";

        _dgvConnectedUsers.AllowUserToAddRows = false;
        _dgvConnectedUsers.AllowUserToDeleteRows = false;
        _dgvConnectedUsers.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
        _dgvConnectedUsers.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        _dgvConnectedUsers.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[]
        {
            _colUid,
            _colDisplayName,
            _colEndpoint,
            _colSessionState
        });
        _dgvConnectedUsers.Dock = System.Windows.Forms.DockStyle.Fill;
        _dgvConnectedUsers.Name = "_dgvConnectedUsers";
        _dgvConnectedUsers.ReadOnly = true;
        _dgvConnectedUsers.RowHeadersVisible = false;
        _dgvConnectedUsers.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;

        _colUid.HeaderText = "UID";
        _colUid.Name = "_colUid";
        _colDisplayName.HeaderText = "DisplayName";
        _colDisplayName.Name = "_colDisplayName";
        _colEndpoint.HeaderText = "Endpoint";
        _colEndpoint.Name = "_colEndpoint";
        _colSessionState.HeaderText = "Session State";
        _colSessionState.Name = "_colSessionState";

        // _grpLogs
        _grpLogs.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
        _grpLogs.Controls.Add(_lstLogs);
        _grpLogs.Location = new System.Drawing.Point(16, 412);
        _grpLogs.Name = "_grpLogs";
        _grpLogs.Size = new System.Drawing.Size(768, 180);
        _grpLogs.TabStop = false;
        _grpLogs.Text = "System Logs (tối đa 200 dòng gần nhất)";

        _lstLogs.Dock = System.Windows.Forms.DockStyle.Fill;
        _lstLogs.Font = new System.Drawing.Font("Consolas", 9F);
        _lstLogs.HorizontalScrollbar = true;
        _lstLogs.Name = "_lstLogs";

        // ServerForm
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        ClientSize = new System.Drawing.Size(800, 608);
        Controls.Add(_lblTitle);
        Controls.Add(_lblStatus);
        Controls.Add(_grpConfig);
        Controls.Add(_tblStats);
        Controls.Add(_grpUsers);
        Controls.Add(_grpLogs);
        MinimumSize = new System.Drawing.Size(680, 520);
        Name = "ServerForm";
        StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        Text = "UDM_08 Server Manager";

        _grpConfig.ResumeLayout(false);
        _grpConfig.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)_numPort).EndInit();
        ((System.ComponentModel.ISupportInitialize)_numMaxConnections).EndInit();
        _tblStats.ResumeLayout(false);
        _tblStats.PerformLayout();
        _grpUsers.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)_dgvConnectedUsers).EndInit();
        _grpLogs.ResumeLayout(false);
        ResumeLayout(false);
        PerformLayout();
    }
}