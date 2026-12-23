using System;
using System.Drawing;
using System.Windows.Forms;

namespace Chat.Client.Controls;

public partial class EmojiPicker : UserControl
{
    private static readonly string[] DefaultEmojis =
    [
        "😀", "😃", "😄", "😁", "😆", "😅",
        "😂", "🤣", "😊", "😍", "😘", "😎",
        "😢", "😭", "😡", "😱", "🤔", "😴",
        "👍", "👎", "👏", "🙏", "❤️", "🎉"
    ];

    public event EventHandler<string>? EmojiSelected;

    public EmojiPicker()
    {
        InitializeComponent();
        LoadEmojiButtons();
    }

    private void LoadEmojiButtons()
    {
        _emojiPanel.SuspendLayout();
        _emojiPanel.Controls.Clear();

        foreach (string emoji in DefaultEmojis)
        {
            var button = new Button
            {
                Text = emoji,
                Width = 38,
                Height = 38,
                Margin = new Padding(2),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.White,
                Font = new Font("Segoe UI Emoji", 14f, FontStyle.Regular, GraphicsUnit.Point),
                Cursor = Cursors.Hand,
                Tag = emoji,
                TabStop = false
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(230, 240, 255);
            button.Click += EmojiButton_Click;

            _emojiPanel.Controls.Add(button);
        }

        _emojiPanel.ResumeLayout();
    }

    private void EmojiButton_Click(object? sender, EventArgs e)
    {
        if (sender is Button { Tag: string emoji })
        {
            EmojiSelected?.Invoke(this, emoji);
        }
    }
}