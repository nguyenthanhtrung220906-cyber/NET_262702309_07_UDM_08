using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using Chat.Client.Services;

namespace Chat.Client.Controls
{
    public partial class AvatarPicker : UserControl
    {
        private AvatarService? _avatarService;
        private readonly PictureBox[] _boxes = new PictureBox[AvatarService.AvatarCount];
        private int _selectedAvatarId = AvatarService.DefaultAvatarId;

        public event EventHandler<int>? AvatarSelected;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SelectedAvatarId
        {
            get => _selectedAvatarId;
            set
            {
                int normalized = AvatarService.IsValidAvatarId(value)
                    ? value
                    : AvatarService.DefaultAvatarId;

                if (_selectedAvatarId == normalized)
                    return;

                _selectedAvatarId = normalized;
                UpdateSelectionBorder();
                AvatarSelected?.Invoke(this, _selectedAvatarId);
            }
        }

        public AvatarPicker()
        {
            InitializeComponent();
            BuildAvatarGrid();
        }

        public void Initialize(AvatarService avatarService)
        {
            _avatarService = avatarService ?? throw new ArgumentNullException(nameof(avatarService));
            RefreshImages();
            UpdateSelectionBorder();
        }

        private void BuildAvatarGrid()
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 2,
                Padding = new Padding(4)
            };

            for (int c = 0; c < 4; c++)
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            for (int r = 0; r < 2; r++)
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            for (int id = 0; id < AvatarService.AvatarCount; id++)
            {
                int capturedId = id;
                var pb = new PictureBox
                {
                    Dock = DockStyle.Fill,
                    Margin = new Padding(6),
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Cursor = Cursors.Hand,
                    BackColor = Color.Transparent,
                    Tag = capturedId,
                    BorderStyle = BorderStyle.FixedSingle
                };

                pb.Click += (_, _) => SelectedAvatarId = capturedId;
                _boxes[id] = pb;
                grid.Controls.Add(pb, id % 4, id / 4);
            }

            Controls.Clear();
            Controls.Add(grid);
        }

        private void RefreshImages()
        {
            if (_avatarService is null) return;

            for (int id = 0; id < _boxes.Length; id++)
            {
                _boxes[id].Image = _avatarService.GetAvatar(id);
            }
        }

        private void UpdateSelectionBorder()
        {
            for (int id = 0; id < _boxes.Length; id++)
            {
                if (_boxes[id] is null) continue;
                bool isSelected = id == _selectedAvatarId;
                _boxes[id].BackColor = isSelected ? Color.FromArgb(209, 232, 255) : Color.Transparent;
                _boxes[id].Padding = isSelected ? new Padding(3) : Padding.Empty;
            }
        }
    }
}
