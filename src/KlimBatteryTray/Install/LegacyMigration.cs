using System;
using System.Threading;
using KlimBatteryTray.Config;
using Microsoft.Win32;

namespace KlimBatteryTray.Install
{
    /// <summary>
    /// Takes over from the former PowerShell script (KlimBlazeBattery_vX.Y.ps1, versions 1.5 / 1.6):
    /// closes it, removes its autostart entry and keeps its refresh interval.
    /// </summary>
    internal static class LegacyMigration
    {
        private const string LegacyName = "KlimBlazeBattery";
        private const string LegacySettingsKey = @"Software\KlimBlazeBattery";

        public static void Run()
        {
            try
            {
                CloseRunningScript();
                using (var run = Registry.CurrentUser.OpenSubKey(AppInfo.RunRegistryKey, true))
                {
                    if (run?.GetValue(LegacyName) != null)
                    {
                        run.DeleteValue(LegacyName, false);
                        Log.Info("Removed the autostart entry of the PowerShell version");
                    }
                }
                using (var legacy = Registry.CurrentUser.OpenSubKey(LegacySettingsKey))
                {
                    if (legacy?.GetValue("PollSeconds") is int seconds && !Settings.HasValue("PollSeconds"))
                    {
                        Settings.PollSeconds = seconds;
                        Log.Info($"Kept the refresh interval of the PowerShell version ({seconds} s)");
                    }
                }
                Registry.CurrentUser.DeleteSubKeyTree(LegacySettingsKey, false);
            }
            catch (Exception ex)
            {
                Log.Error("Migration from the PowerShell version failed", ex);
            }
        }

        private static void CloseRunningScript()
        {
            if (!EventWaitHandle.TryOpenExisting(@"Local\" + LegacyName + "-quit", out EventWaitHandle quit)) return;
            using (quit)
            {
                quit.Set();
                if (!Mutex.TryOpenExisting(@"Local\" + LegacyName, out Mutex mutex)) return;
                using (mutex)
                {
                    bool acquired;
                    try
                    {
                        acquired = mutex.WaitOne(5000);
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }
                    if (acquired)
                    {
                        mutex.ReleaseMutex();
                        Log.Info("Closed the running PowerShell version");
                    }
                }
            }
        }
    }
}
