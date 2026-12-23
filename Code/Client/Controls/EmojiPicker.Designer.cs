namespace Chat.Client.Controls;

partial class EmojiPicker
{
    private System.Windows.Forms.FlowLayoutPanel _emojiPanel = null!;

    private void InitializeComponent()
    {
        _emojiPanel = new System.Windows.Forms.FlowLayoutPanel();
        SuspendLayout();

        //
        // _emojiPanel
        //
        _emojiPanel.AutoScroll = true;
        _emojiPanel.BackColor = System.Drawing.Color.White;
        _emojiPanel.Dock = System.Windows.Forms.DockStyle.Fill;
        _emojiPanel.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight;
        _emojiPanel.Location = new System.Drawing.Point(0, 0);
        _emojiPanel.Margin = new System.Windows.Forms.Padding(0);
        _emojiPanel.Name = "_emojiPanel";
        _emojiPanel.Padding = new System.Windows.Forms.Padding(4);
        _emojiPanel.Size = new System.Drawing.Size(264, 180);
        _emojiPanel.TabIndex = 0;
        _emojiPanel.WrapContents = true;

        //
        // EmojiPicker
        //
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        BackColor = System.Drawing.Color.White;
        BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
        Controls.Add(_emojiPanel);
        Name = "EmojiPicker";
        Size = new System.Drawing.Size(264, 180);
        ResumeLayout(false);
    }
}