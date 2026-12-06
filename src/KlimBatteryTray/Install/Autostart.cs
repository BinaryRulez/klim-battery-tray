using System;
using Microsoft.Win32;

namespace KlimBatteryTray.Install
{
    /// <summary>Start with the Windows session (HKCU\...\Run). No admin rights needed.</summary>
    internal static class Autostart
    {
        public static void Enable(string exePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AppInfo.RunRegistryKey))
                    key?.SetValue(AppInfo.Id, "\"" + exePath + "\"", RegistryValueKind.String);
            }
            catch (Exception ex)
            {
                Log.Error("Enabling autostart failed", ex);
            }
        }

        public static void Disable()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppInfo.RunRegistryKey, true))
                    key?.DeleteValue(AppInfo.Id, false);
            }
            catch (Exception ex)
            {
                Log.Error("Disabling autostart failed", ex);
            }
        }

        public static bool IsEnabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppInfo.RunRegistryKey))
                    return key?.GetValue(AppInfo.Id) != null;
            }
        }
    }
}
