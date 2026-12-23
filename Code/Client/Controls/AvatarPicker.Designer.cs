#nullable enable
namespace Chat.Client.Controls
{
    partial class AvatarPicker
    {
        private System.ComponentModel.IContainer? components = null;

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
            this.SuspendLayout();
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.Name = "AvatarPicker";
            this.Size = new System.Drawing.Size(340, 180);
            this.ResumeLayout(false);
        }
    }
}
