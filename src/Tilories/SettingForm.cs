using System.Drawing;
using System.Windows.Forms;

namespace Tilories
{
    /// <summary>Placeholder settings window; replaced by the real UI in T5.</summary>
    public class SettingForm : Form
    {
        public SettingForm()
        {
            Text = $"{App.Name} Settings";
            Icon = Resources.AppIcon;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(400, 160);
            Controls.Add(new Label
            {
                Text = "Settings are not implemented yet.",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
            });
        }

        public void ShowFront()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }

            Activate();
        }
    }
}
