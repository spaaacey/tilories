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
        private ToolStripMenuItem _pauseItem;
        private ToolStripMenuItem _startupItem;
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
            UpdateTrayText();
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

            _pauseItem = new ToolStripMenuItem("Pause", null, OnPause)
            {
                CheckOnClick = true,
                Checked = _store.Paused,
            };
            SetMenuStyle(_pauseItem);
            _contextMenu.Items.Add(_pauseItem);

            var item = new ToolStripMenuItem("Ignore an app\u2026", null, OnIgnoreApp);
            SetMenuStyle(item);
            _contextMenu.Items.Add(item);

            item = new ToolStripMenuItem("Settings", Resources.SettingIcon.ToBitmap(), OnSetting);
            SetMenuStyle(item);
            _contextMenu.Items.Add(item);

            _startupItem = new ToolStripMenuItem("Start with Windows", null, OnStartup)
            {
                CheckOnClick = true,
                Checked = SafeStartupStatus(),
            };
            SetMenuStyle(_startupItem);
            _contextMenu.Items.Add(_startupItem);
            _contextMenu.Opening += (s, e) => _startupItem.Checked = SafeStartupStatus();

            item = new ToolStripMenuItem("Exit", Resources.ExitIcon.ToBitmap(), OnExit);
            SetMenuStyle(item);
            _contextMenu.Items.Add(item);
        }

        private static bool SafeStartupStatus()
        {
            try
            {
                return SystemStartup.StartupStatus();
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void OnPause(object sender, EventArgs e)
        {
            _store.Paused = _pauseItem.Checked;
            UpdateTrayText();
        }

        private void OnStartup(object sender, EventArgs e)
        {
            try
            {
                if (_startupItem.Checked)
                {
                    SystemStartup.AddToStartup();
                }
                else
                {
                    SystemStartup.RemoveFromStartup();
                }
            }
            catch (Exception ex)
            {
                Log.Append(ex.Message);
                _startupItem.Checked = SafeStartupStatus();
            }
        }

        private void UpdateTrayText()
        {
            _trayIcon.Text = _store.Paused ? $"{App.Name} (paused)" : App.Name;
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
            ShowSettings(false);
        }

        private void OnIgnoreApp(object sender, EventArgs e)
        {
            ShowSettings(true);
        }

        private void ShowSettings(bool ignoredTab)
        {
            if (_settingForm == null || _settingForm.IsDisposed)
            {
                _settingForm = new SettingForm(_store);
            }

            SetIconMode();
            _settingForm.ShowFront(ignoredTab);
        }

        private void SetIconMode()
        {
            var darkMode = ThemeDetect.IsDarkModeEnable();
            _trayIcon.Icon = darkMode ? Resources.AppIcon_light : Resources.AppIcon;
        }
    }
}
