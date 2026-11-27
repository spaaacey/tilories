using System;
using System.Drawing;
using System.Windows.Forms;
using Tilories.Core.Theme;
using Tilories.Core.WindowControl;
using Tilories.Logic;
using Tilories.Utils;

namespace Tilories
{
    public class TrayContext : ApplicationContext
    {
        private static readonly Padding ContextMenuPadding = new Padding(6, 6, 6, 6);

        private readonly ContextMenuStrip _contextMenu = new ContextMenuStrip();
        private readonly NotifyIcon _trayIcon;
        private SettingForm _settingForm;
        private readonly PlacementStore _store = new PlacementStore();
        private readonly WindowWatcher _watcher;

        public TrayContext()
        {
            Log.SetLogPath(Helper.GeApplicationDataPath());

            _store.Load(PlacementStore.ResolvePath(
                App.StartupPath,
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)));

            _watcher = new WindowWatcher(_store, Log.Debug);

            _trayIcon = BuildTrayIcon();
            SetIconMode();
        }

        private NotifyIcon BuildTrayIcon()
        {
            _contextMenu.RenderMode = ToolStripRenderMode.System;
            _contextMenu.BackColor = SystemColors.Window;
            _contextMenu.ForeColor = SystemColors.ControlText;
            _contextMenu.ShowCheckMargin = false;
            _contextMenu.ShowImageMargin = true;

            _contextMenu.Font = Helper.ChangeFontSize(_contextMenu.Font, 10F);
            var imageSize = (int)Math.Round(_contextMenu.Font.Height * 0.9);
            _contextMenu.ImageScalingSize = new Size(imageSize, imageSize);
            BuildContextMenu();

            var trayIcon = new NotifyIcon
            {
                Icon = Resources.AppIcon,
                Visible = true,
                ContextMenuStrip = _contextMenu,
                Text = App.Name,
            };

            trayIcon.DoubleClick += OnSetting;
            return trayIcon;
        }

        private void BuildContextMenu()
        {
            _contextMenu.Items.Clear();

            var item = new ToolStripMenuItem("Settings", Resources.SettingIcon.ToBitmap(), OnSetting);
            SetMenuStyle(item);
            _contextMenu.Items.Add(item);
            item = new ToolStripMenuItem("Exit", Resources.ExitIcon.ToBitmap(), OnExit);
            SetMenuStyle(item);
            _contextMenu.Items.Add(item);
        }

        private static void SetMenuStyle(ToolStripItem m)
        {
            m.Margin = ContextMenuPadding;
            m.MouseEnter += (s, e) => ((ToolStripItem)s).ForeColor = Color.White;
            m.MouseLeave += (s, e) => ((ToolStripItem)s).ForeColor = SystemColors.ControlText;
        }

        private void OnExit(object sender, EventArgs e)
        {
            _settingForm?.Close();
            _watcher?.Dispose();
            _store.FlushAsync().GetAwaiter().GetResult();
            _store.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            ExitThread();
        }

        private void OnSetting(object sender, EventArgs e)
        {
            if (_settingForm == null || _settingForm.IsDisposed)
            {
                _settingForm = new SettingForm();
            }

            SetIconMode();
            _settingForm.ShowFront();
        }

        private void SetIconMode()
        {
            var darkMode = ThemeDetect.IsDarkModeEnable();
            _trayIcon.Icon = darkMode ? Resources.AppIcon_light : Resources.AppIcon;
        }
    }
}
