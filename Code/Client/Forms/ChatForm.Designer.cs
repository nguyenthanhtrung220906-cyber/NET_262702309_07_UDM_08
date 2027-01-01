using Chat.Client.Controls;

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
    private TableLayoutPanel _searchLayout = null!;
    private TextBox _uidInput = null!;
    private Button _searchButton = null!;
    private Panel _searchResultPanel = null!;
    private TableLayoutPanel _resultCard = null!;
    private PictureBox _resultAvatar = null!;
    private Label _resultName = null!;
    private Label _resultUid = null!;
    private Label _resultPresence = null!;
    private Button _openResult = null!;
    private Label _searchNotice = null!;
    private Label _contactsTitle = null!;
    private Panel _contactsPanel = null!;
    private Label _noContacts = null!;
    private TableLayoutPanel _contactHeader = null!;
    private PictureBox _contactAvatar = null!;
    private Label _contactName = null!;
    private Label _contactDetails = null!;
    private Panel _messagesPanel = null!;
    private FlowLayoutPanel _history = null!;
    private Label _emptyConversation = null!;
    private TableLayoutPanel _sessionLayout = null!;
    private Label _connectionStatus = null!;
    private Button _sessionButton = null!;
    private ReplyPreview _replyPreview = null!;
    private TableLayoutPanel _composerLayout = null!;
    private TextBox _messageInput = null!;
    private Button _emojiButton = null!;
    private Button _sendButton = null!;
    private Label _composerHint = null!;
    private Label _lengthLabel = null!;

    private void InitializeComponent()
    {
        _mainLayout = new TableLayoutPanel();
        _sidebarLayout = new TableLayoutPanel();
        _conversationLayout = new TableLayoutPanel();
        _profileLayout = new TableLayoutPanel();
        _profileAvatar = new PictureBox();
        _profileName = new Label();
        _uidLink = new LinkLabel();
        _searchLayout = new TableLayoutPanel();
        _uidInput = new TextBox();
        _searchButton = new Button();
        _searchResultPanel = new Panel();
        _resultCard = new TableLayoutPanel();
        _resultAvatar = new PictureBox();
        _resultName = new Label();
        _resultUid = new Label();
        _resultPresence = new Label();
        _openResult = new Button();
        _searchNotice = new Label();
        _contactsTitle = new Label();
        _contactsPanel = new Panel();
        _noContacts = new Label();
        _contactHeader = new TableLayoutPanel();
        _contactAvatar = new PictureBox();
        _contactName = new Label();
        _contactDetails = new Label();
        _messagesPanel = new Panel();
        _history = new FlowLayoutPanel();
        _emptyConversation = new Label();
        _sessionLayout = new TableLayoutPanel();
        _connectionStatus = new Label();
        _sessionButton = new Button();
        _replyPreview = new ReplyPreview();
        _composerLayout = new TableLayoutPanel();
        _messageInput = new TextBox();
        _emojiButton = new Button();
        _sendButton = new Button();
        _composerHint = new Label();
        _lengthLabel = new Label();
        ((System.ComponentModel.ISupportInitialize)_profileAvatar).BeginInit();
        ((System.ComponentModel.ISupportInitialize)_contactAvatar).BeginInit();
        _mainLayout.SuspendLayout();
        _sidebarLayout.SuspendLayout();
        _conversationLayout.SuspendLayout();
        _profileLayout.SuspendLayout();
        _searchLayout.SuspendLayout();
        _searchResultPanel.SuspendLayout();
        _resultCard.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)_resultAvatar).BeginInit();
        _contactsPanel.SuspendLayout();
        _contactHeader.SuspendLayout();
        _messagesPanel.SuspendLayout();
        _sessionLayout.SuspendLayout();
        _composerLayout.SuspendLayout();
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
        _sidebarLayout.Controls.Add(_searchLayout, 0, 1);
        _sidebarLayout.Controls.Add(_searchResultPanel, 0, 2);
        _sidebarLayout.Controls.Add(_contactsTitle, 0, 3);
        _sidebarLayout.Controls.Add(_contactsPanel, 0, 4);
        _sidebarLayout.Controls.Add(_sessionLayout, 0, 5);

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
        _conversationLayout.Controls.Add(_contactHeader, 0, 0);
        _conversationLayout.Controls.Add(_messagesPanel, 0, 1);
        _conversationLayout.Controls.Add(_replyPreview, 0, 2);
        _conversationLayout.Controls.Add(_composerLayout, 0, 3);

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

        // _searchLayout
        _searchLayout.Dock = DockStyle.Fill;
        _searchLayout.Margin = new Padding(0);
        _searchLayout.BackColor = Color.White;
        _searchLayout.ColumnCount = 2;
        _searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 66F));
        _searchLayout.RowCount = 1;
        _searchLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _searchLayout.Padding = new Padding(16, 16, 16, 14);
        _searchLayout.Name = "_searchLayout";
        _searchLayout.TabIndex = 1;
        _searchLayout.Controls.Add(_uidInput, 0, 0);
        _searchLayout.Controls.Add(_searchButton, 1, 0);

        // _uidInput
        _uidInput.AccessibleName = "UID cần tìm";
        _uidInput.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _uidInput.BorderStyle = BorderStyle.FixedSingle;
        _uidInput.Enabled = false;
        _uidInput.AccessibleDescription = "Đúng 6 chữ số. Enter để tìm, Esc để xóa.";
        _uidInput.KeyDown += UidInputKeyDown;
        _uidInput.TextChanged += UidInputChanged;
        _uidInput.Margin = new Padding(0, 0, 10, 0);
        _uidInput.PlaceholderText = "Nhập UID 6 chữ số";
        _uidInput.Name = "_uidInput";
        _uidInput.TabIndex = 0;

        // _searchButton
        _searchButton.Dock = DockStyle.Fill;
        _searchButton.Margin = new Padding(0);
        _searchButton.BackColor = Color.FromArgb(239, 242, 255);
        _searchButton.Cursor = Cursors.Hand;
        _searchButton.Enabled = false;
        _searchButton.FlatAppearance.BorderSize = 0;
        _searchButton.FlatStyle = FlatStyle.Flat;
        _searchButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _searchButton.ForeColor = Color.FromArgb(64, 70, 180);
        _searchButton.Text = "Tìm";
        _searchButton.UseVisualStyleBackColor = false;
        _searchButton.Name = "_searchButton";
        _searchButton.TabIndex = 1;
        _searchButton.Click += SearchUid;

        // _searchResultPanel
        _searchResultPanel.Dock = DockStyle.Fill;
        _searchResultPanel.Margin = new Padding(10, 0, 10, 6);
        _searchResultPanel.BackColor = Color.FromArgb(239, 242, 255);
        _searchResultPanel.Size = new Size(281, 92);
        _searchResultPanel.Visible = false;
        _searchResultPanel.Name = "_searchResultPanel";
        _searchResultPanel.AccessibleName = "Kết quả tìm UID";
        _searchResultPanel.TabIndex = 2;
        _searchResultPanel.Controls.Add(_resultCard);
        _searchResultPanel.Controls.Add(_searchNotice);

        // Hồ sơ công khai và nút Chat
        _resultCard.Name = "_resultCard";
        _resultCard.Dock = DockStyle.Fill;
        _resultCard.Padding = new Padding(10, 7, 10, 7);
        _resultCard.ColumnCount = 3;
        _resultCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
        _resultCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _resultCard.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64F));
        _resultCard.RowCount = 3;
        _resultCard.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));
        _resultCard.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
        _resultCard.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));
        _resultCard.Controls.Add(_resultAvatar, 0, 0);
        _resultCard.SetRowSpan(_resultAvatar, 3);
        _resultCard.Controls.Add(_resultName, 1, 0);
        _resultCard.Controls.Add(_resultUid, 1, 1);
        _resultCard.Controls.Add(_resultPresence, 1, 2);
        _resultCard.Controls.Add(_openResult, 2, 0);
        _resultCard.SetRowSpan(_openResult, 3);

        _resultAvatar.Name = "_resultAvatar";
        _resultAvatar.Dock = DockStyle.Fill;
        _resultAvatar.Margin = new Padding(0, 0, 10, 0);
        _resultAvatar.SizeMode = PictureBoxSizeMode.Zoom;
        _resultAvatar.TabStop = false;

        _resultName.Name = "_resultName";
        _resultName.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _resultName.ForeColor = Color.FromArgb(30, 40, 68);
        _resultName.UseMnemonic = false;
        _resultName.Dock = DockStyle.Fill;
        _resultName.Margin = new Padding(0, 0, 4, 0);
        _resultName.AutoEllipsis = true;
        _resultName.TextAlign = ContentAlignment.MiddleLeft;

        _resultUid.Name = "_resultUid";
        _resultUid.ForeColor = Color.FromArgb(80, 95, 118);
        _resultUid.UseMnemonic = false;
        _resultUid.Dock = DockStyle.Fill;
        _resultUid.Margin = new Padding(0, 0, 4, 0);
        _resultUid.AutoEllipsis = true;
        _resultUid.TextAlign = ContentAlignment.MiddleLeft;

        _resultPresence.Name = "_resultPresence";
        _resultPresence.Font = new Font("Segoe UI", 9.5F);
        _resultPresence.UseMnemonic = false;
        _resultPresence.Dock = DockStyle.Fill;
        _resultPresence.Margin = new Padding(0, 0, 4, 0);
        _resultPresence.AutoEllipsis = true;
        _resultPresence.TextAlign = ContentAlignment.MiddleLeft;

        _openResult.Name = "_openResult";
        _openResult.AccessibleName = "Mở cuộc trò chuyện";
        _openResult.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _openResult.Margin = Padding.Empty;
        _openResult.Height = 36;
        _openResult.Text = "Chat";
        _openResult.Cursor = Cursors.Hand;
        _openResult.BackColor = Color.FromArgb(64, 70, 180);
        _openResult.ForeColor = Color.White;
        _openResult.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _openResult.FlatStyle = FlatStyle.Flat;
        _openResult.FlatAppearance.BorderSize = 0;
        _openResult.UseVisualStyleBackColor = false;
        _openResult.Click += OpenSearchResult;

        _searchNotice.Name = "_searchNotice";
        _searchNotice.Dock = DockStyle.Fill;
        _searchNotice.Padding = new Padding(10, 0, 10, 0);
        _searchNotice.TextAlign = ContentAlignment.MiddleLeft;
        _searchNotice.Font = new Font("Segoe UI", 9.5F);
        _searchNotice.UseMnemonic = false;
        _searchNotice.Visible = false;

        // _contactsTitle
        _contactsTitle.Dock = DockStyle.Fill;
        _contactsTitle.Margin = new Padding(0);
        _contactsTitle.AutoEllipsis = true;
        _contactsTitle.ForeColor = Color.FromArgb(30, 40, 68);
        _contactsTitle.Text = "Liên hệ";
        _contactsTitle.TextAlign = ContentAlignment.MiddleLeft;
        _contactsTitle.UseMnemonic = false;
        _contactsTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        _contactsTitle.Padding = new Padding(14, 0, 0, 0);
        _contactsTitle.Name = "_contactsTitle";
        _contactsTitle.TabIndex = 3;

        // _contactsPanel
        _contactsPanel.Dock = DockStyle.Fill;
        _contactsPanel.Margin = new Padding(0);
        _contactsPanel.AccessibleName = "Danh sách liên hệ";
        _contactsPanel.AutoScroll = true;
        _contactsPanel.Name = "_contactsPanel";
        _contactsPanel.TabIndex = 4;
        _contactsPanel.Controls.Add(_noContacts);

        // _noContacts
        _noContacts.Dock = DockStyle.Fill;
        _noContacts.Margin = new Padding(0);
        _noContacts.AutoEllipsis = true;
        _noContacts.ForeColor = Color.FromArgb(80, 95, 118);
        _noContacts.Text = "Chưa có liên hệ";
        _noContacts.TextAlign = ContentAlignment.TopLeft;
        _noContacts.UseMnemonic = false;
        _noContacts.Padding = new Padding(14, 10, 14, 0);
        _noContacts.Name = "_noContacts";
        _noContacts.TabIndex = 0;

        // _contactHeader
        _contactHeader.Dock = DockStyle.Fill;
        _contactHeader.Margin = new Padding(0);
        _contactHeader.BackColor = Color.White;
        _contactHeader.ColumnCount = 2;
        _contactHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64F));
        _contactHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _contactHeader.RowCount = 2;
        _contactHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _contactHeader.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _contactHeader.Padding = new Padding(22, 14, 22, 14);
        _contactHeader.Name = "_contactHeader";
        _contactHeader.TabIndex = 0;
        _contactHeader.Controls.Add(_contactAvatar, 0, 0);
        _contactHeader.SetRowSpan(_contactAvatar, 2);
        _contactHeader.Controls.Add(_contactName, 1, 0);
        _contactHeader.Controls.Add(_contactDetails, 1, 1);

        // _contactAvatar
        _contactAvatar.Dock = DockStyle.Fill;
        _contactAvatar.Margin = new Padding(0, 7, 12, 7);
        _contactAvatar.SizeMode = PictureBoxSizeMode.Zoom;
        _contactAvatar.TabStop = false;
        _contactAvatar.Name = "_contactAvatar";
        _contactAvatar.TabIndex = 0;

        // _contactName
        _contactName.Dock = DockStyle.Fill;
        _contactName.Margin = new Padding(0);
        _contactName.AutoEllipsis = true;
        _contactName.ForeColor = Color.FromArgb(30, 40, 68);
        _contactName.Text = "Trò chuyện riêng";
        _contactName.TextAlign = ContentAlignment.BottomLeft;
        _contactName.UseMnemonic = false;
        _contactName.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
        _contactName.Name = "_contactName";
        _contactName.TabIndex = 1;

        // _contactDetails
        _contactDetails.Dock = DockStyle.Fill;
        _contactDetails.Margin = new Padding(0);
        _contactDetails.AutoEllipsis = true;
        _contactDetails.ForeColor = Color.FromArgb(80, 95, 118);
        _contactDetails.Text = "Chưa chọn liên hệ";
        _contactDetails.TextAlign = ContentAlignment.MiddleLeft;
        _contactDetails.UseMnemonic = false;
        _contactDetails.Name = "_contactDetails";
        _contactDetails.TabIndex = 2;

        // _messagesPanel
        _messagesPanel.Dock = DockStyle.Fill;
        _messagesPanel.Margin = new Padding(0);
        _messagesPanel.AccessibleName = "Nội dung cuộc trò chuyện";
        _messagesPanel.AutoScroll = false;
        _messagesPanel.Padding = new Padding(20, 12, 20, 12);
        _messagesPanel.Name = "_messagesPanel";
        _messagesPanel.TabIndex = 1;
        _messagesPanel.Controls.Add(_emptyConversation);
        _messagesPanel.Controls.Add(_history);

        // Một hàng mỗi tin nhắn. Hàng tự đo lại chiều cao khi cửa sổ đổi kích thước.
        _history.Name = "conversationHistory";
        _history.AccessibleName = "Lịch sử trò chuyện";
        _history.Dock = DockStyle.Fill;
        _history.FlowDirection = FlowDirection.TopDown;
        _history.WrapContents = false;
        _history.AutoScroll = true;
        _history.Visible = false;
        _history.TabIndex = 1;

        // _emptyConversation
        _emptyConversation.Dock = DockStyle.Fill;
        _emptyConversation.Margin = new Padding(0);
        _emptyConversation.AutoEllipsis = true;
        _emptyConversation.ForeColor = Color.FromArgb(80, 95, 118);
        _emptyConversation.Text = "Chọn một liên hệ để bắt đầu trò chuyện.";
        _emptyConversation.TextAlign = ContentAlignment.MiddleCenter;
        _emptyConversation.UseMnemonic = false;
        _emptyConversation.Name = "_emptyConversation";
        _emptyConversation.TabIndex = 0;

        // _sessionLayout
        _sessionLayout.Dock = DockStyle.Fill;
        _sessionLayout.Margin = new Padding(0);
        _sessionLayout.BackColor = Color.FromArgb(245, 247, 252);
        _sessionLayout.ColumnCount = 2;
        _sessionLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _sessionLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128F));
        _sessionLayout.RowCount = 1;
        _sessionLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _sessionLayout.Padding = new Padding(14, 14, 14, 14);
        _sessionLayout.Name = "_sessionLayout";
        _sessionLayout.TabIndex = 5;
        _sessionLayout.Controls.Add(_connectionStatus, 0, 0);
        _sessionLayout.Controls.Add(_sessionButton, 1, 0);

        // _connectionStatus
        _connectionStatus.Dock = DockStyle.Fill;
        _connectionStatus.Margin = new Padding(0);
        _connectionStatus.AutoEllipsis = true;
        _connectionStatus.ForeColor = Color.FromArgb(80, 95, 118);
        _connectionStatus.Text = "Chưa kết nối";
        _connectionStatus.TextAlign = ContentAlignment.MiddleLeft;
        _connectionStatus.UseMnemonic = false;
        _connectionStatus.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _connectionStatus.Name = "_connectionStatus";
        _connectionStatus.TabIndex = 0;

        // _sessionButton
        _sessionButton.Dock = DockStyle.Fill;
        _sessionButton.Margin = new Padding(0);
        _sessionButton.BackColor = Color.FromArgb(239, 242, 255);
        _sessionButton.Cursor = Cursors.Hand;
        _sessionButton.Enabled = false;
        _sessionButton.FlatAppearance.BorderSize = 0;
        _sessionButton.FlatStyle = FlatStyle.Flat;
        _sessionButton.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _sessionButton.ForeColor = Color.FromArgb(64, 70, 180);
        _sessionButton.Text = "Đăng nhập lại";
        _sessionButton.UseVisualStyleBackColor = false;
        _sessionButton.Name = "_sessionButton";
        _sessionButton.TabIndex = 1;

        // _replyPreview
        _replyPreview.Dock = DockStyle.Fill;
        _replyPreview.Margin = new Padding(0);
        _replyPreview.Size = new Size(758, 64);
        _replyPreview.Visible = false;
        _replyPreview.Name = "_replyPreview";
        _replyPreview.TabIndex = 2;

        // _composerLayout
        _composerLayout.Dock = DockStyle.Fill;
        _composerLayout.Margin = new Padding(0);
        _composerLayout.BackColor = Color.White;
        _composerLayout.ColumnCount = 3;
        _composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76F));
        _composerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86F));
        _composerLayout.RowCount = 2;
        _composerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _composerLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
        _composerLayout.Padding = new Padding(18, 16, 18, 6);
        _composerLayout.Name = "_composerLayout";
        _composerLayout.TabIndex = 3;
        _composerLayout.Controls.Add(_messageInput, 0, 0);
        _composerLayout.Controls.Add(_emojiButton, 1, 0);
        _composerLayout.Controls.Add(_sendButton, 2, 0);
        _composerLayout.Controls.Add(_composerHint, 0, 1);
        _composerLayout.SetColumnSpan(_composerHint, 2);
        _composerLayout.Controls.Add(_lengthLabel, 2, 1);

        // _messageInput
        _messageInput.Dock = DockStyle.Fill;
        _messageInput.Margin = new Padding(0, 0, 12, 0);
        _messageInput.AccessibleName = "Nội dung tin nhắn";
        _messageInput.AcceptsReturn = true;
        _messageInput.WordWrap = true;
        _messageInput.AccessibleDescription = "Enter để gửi, Shift + Enter để xuống dòng";
        _messageInput.KeyDown += MessageInputKeyDown;
        _messageInput.BorderStyle = BorderStyle.FixedSingle;
        _messageInput.Enabled = false;
        _messageInput.Font = new Font("Segoe UI", 11F);
        _messageInput.Multiline = true;
        _messageInput.PlaceholderText = "Nhập tin nhắn…  (Shift + Enter để xuống dòng)";
        _messageInput.ScrollBars = ScrollBars.Vertical;
        _messageInput.Name = "_messageInput";
        _messageInput.TabIndex = 0;

        // _emojiButton
        _emojiButton.Dock = DockStyle.Fill;
        _emojiButton.Margin = new Padding(0, 0, 8, 0);
        _emojiButton.BackColor = Color.FromArgb(239, 242, 255);
        _emojiButton.Cursor = Cursors.Hand;
        _emojiButton.Enabled = false;
        _emojiButton.FlatAppearance.BorderSize = 0;
        _emojiButton.FlatStyle = FlatStyle.Flat;
        _emojiButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _emojiButton.ForeColor = Color.FromArgb(64, 70, 180);
        _emojiButton.Text = "Emoji";
        _emojiButton.UseVisualStyleBackColor = false;
        _emojiButton.Name = "_emojiButton";
        _emojiButton.TabIndex = 1;

        // _sendButton
        _sendButton.Dock = DockStyle.Fill;
        _sendButton.Margin = new Padding(0);
        _sendButton.BackColor = Color.FromArgb(239, 242, 255);
        _sendButton.Cursor = Cursors.Hand;
        _sendButton.Enabled = false;
        _sendButton.FlatAppearance.BorderSize = 0;
        _sendButton.FlatStyle = FlatStyle.Flat;
        _sendButton.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _sendButton.ForeColor = Color.FromArgb(64, 70, 180);
        _sendButton.Text = "Gửi";
        _sendButton.UseVisualStyleBackColor = false;
        _sendButton.Name = "_sendButton";
        _sendButton.TabIndex = 2;

        // _composerHint
        _composerHint.Dock = DockStyle.Fill;
        _composerHint.Margin = new Padding(0);
        _composerHint.AutoEllipsis = true;
        _composerHint.ForeColor = Color.FromArgb(80, 95, 118);
        _composerHint.Text = "Chưa kết nối";
        _composerHint.TextAlign = ContentAlignment.MiddleLeft;
        _composerHint.UseMnemonic = false;
        _composerHint.Font = new Font("Segoe UI", 9F);
        _composerHint.Name = "_composerHint";
        _composerHint.TabIndex = 3;

        // _lengthLabel
        _lengthLabel.Dock = DockStyle.Fill;
        _lengthLabel.Margin = new Padding(0);
        _lengthLabel.AutoEllipsis = true;
        _lengthLabel.ForeColor = Color.FromArgb(80, 95, 118);
        _lengthLabel.Text = "";
        _lengthLabel.TextAlign = ContentAlignment.MiddleRight;
        _lengthLabel.UseMnemonic = false;
        _lengthLabel.Font = new Font("Segoe UI", 9F);
        _lengthLabel.Name = "_lengthLabel";
        _lengthLabel.TabIndex = 4;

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
        ((System.ComponentModel.ISupportInitialize)_contactAvatar).EndInit();
        _composerLayout.ResumeLayout(false);
        _composerLayout.PerformLayout();
        _sessionLayout.ResumeLayout(false);
        _messagesPanel.ResumeLayout(false);
        _contactHeader.ResumeLayout(false);
        _contactsPanel.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)_resultAvatar).EndInit();
        _resultCard.ResumeLayout(false);
        _searchResultPanel.ResumeLayout(false);
        _searchLayout.ResumeLayout(false);
        _searchLayout.PerformLayout();
        _profileLayout.ResumeLayout(false);
        _conversationLayout.ResumeLayout(false);
        _sidebarLayout.ResumeLayout(false);
        _mainLayout.ResumeLayout(false);
        ResumeLayout(false);
    }
}
