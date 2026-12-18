using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LayoutSwitch
{
    internal static class Startup
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string Entry = "LayoutSwitch";
        internal const string Argument = "--startup";

        private static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" " + Argument; }
        }

        internal static bool IsEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && string.Equals(key.GetValue(Entry) as string, Command,
                    StringComparison.OrdinalIgnoreCase);
        }

        internal static void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                    key.SetValue(Entry, Command, RegistryValueKind.String);
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (key != null)
                        key.DeleteValue(Entry, false);
                }
            }
        }
    }
}
