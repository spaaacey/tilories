using System.Windows.Forms;
using Microsoft.Win32;

namespace Tilories.Utils
{
    public static class SystemStartup
    {
        private const string RegPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";

        public static bool StartupStatus()
        {
            var key = Registry.CurrentUser.OpenSubKey(RegPath, true);

            var p = key?.GetValue(nameof(Tilories));
            return p != null;
        }

        public static void AddToStartup()
        {
            var key = Registry.CurrentUser.OpenSubKey(RegPath, true);
            key?.SetValue(nameof(Tilories), Application.ExecutablePath);
        }

        public static void RemoveFromStartup()
        {
            var key = Registry.CurrentUser.OpenSubKey(RegPath, true);
            key?.DeleteValue(nameof(Tilories), false);
        }
    }
}
