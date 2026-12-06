using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using KlimBatteryTray.Config;
using Microsoft.Win32;

namespace KlimBatteryTray.Install
{
    /// <summary>
    /// Per-user installation (no admin rights): copies the exe to %LOCALAPPDATA%\Programs\KlimBatteryTray,
    /// registers it in "Installed apps", adds a Start menu shortcut and starts it with Windows.
    /// </summary>
    internal static class Installer
    {
        /// <summary>Installs (or updates) from the running exe, then starts the installed copy.</summary>
        public static void Install(bool isUpdate, bool launch)
        {
            Log.Info($"{(isUpdate ? "Updating" : "Installing")} from {AppInfo.CurrentExe}");

            // Close the running copy first: its exe file is locked while it runs.
            SingleInstance.ShutdownRunning(includeTest: false);
            LegacyMigration.Run();

            Directory.CreateDirectory(AppInfo.InstallDir);
            if (!AppInfo.IsRunningInstalled) CopyWithRetry(AppInfo.CurrentExe, AppInfo.InstalledExe);

            RegisterUninstallEntry();
            Shortcut.Create(AppInfo.InstalledExe);
            Autostart.Enable(AppInfo.InstalledExe);
            AppConfig.EnsureFileExists();

            if (launch)
            {
                Process.Start(new ProcessStartInfo(AppInfo.InstalledExe, isUpdate ? "--updated" : "--installed")
                {
                    UseShellExecute = false,
                    WorkingDirectory = AppInfo.InstallDir,
                });
            }
            Log.Info("Installation complete");
        }

        /// <summary>Removes everything the application created for the current user.</summary>
        public static void Uninstall()
        {
            Log.Info("Uninstalling");
            SingleInstance.ShutdownRunning(includeTest: true);

            Autostart.Disable();
            Shortcut.Delete();
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(AppInfo.UninstallRegistryKey, false);
            }
            catch (Exception ex)
            {
                Log.Error("Removing the uninstall entry failed", ex);
            }
            Settings.DeleteAll();
            DeleteDirectory(AppInfo.DataDir);   // config, log, diagnostic

            if (AppInfo.IsRunningInstalled)
            {
                // A running exe cannot delete itself: let a hidden cmd.exe remove the folder once we have exited.
                string command = $"/d /c ping 127.0.0.1 -n 4 > nul & rd /s /q \"{AppInfo.InstallDir}\"";
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), command)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetTempPath(),
                });
            }
            else
            {
                DeleteDirectory(AppInfo.InstallDir);
            }
        }

        private static void RegisterUninstallEntry()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(AppInfo.UninstallRegistryKey))
            {
                if (key == null) return;
                string exe = AppInfo.InstalledExe;
                key.SetValue("DisplayName", AppInfo.DisplayName);
                key.SetValue("DisplayVersion", AppInfo.VersionText);
                key.SetValue("Publisher", AppInfo.Publisher);
                key.SetValue("DisplayIcon", exe + ",0");
                key.SetValue("InstallLocation", AppInfo.InstallDir);
                key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                key.SetValue("UninstallString", $"\"{exe}\" --uninstall");
                key.SetValue("QuietUninstallString", $"\"{exe}\" --uninstall --quiet");
                key.SetValue("URLInfoAbout", AppInfo.RepoUrl);
                key.SetValue("HelpLink", AppInfo.RepoUrl + "#readme");
                key.SetValue("URLUpdateInfo", AppInfo.RepoUrl + "/releases");
                key.SetValue("Comments", "Battery level of the KLIM Blaze Pro wireless mouse in the notification area");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                try
                {
                    int sizeKb = (int)Math.Ceiling(new FileInfo(exe).Length / 1024.0);
                    key.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
                }
                catch (IOException)
                {
                    // size is informative only
                }
            }
        }

        private static void CopyWithRetry(string source, string destination)
        {
            string temp = destination + ".new";
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    File.Copy(source, temp, true);
                    if (File.Exists(destination)) File.Delete(destination);
                    File.Move(temp, destination);
                    return;
                }
                catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) && attempt < 20)
                {
                    Thread.Sleep(250);   // the previous instance may still be releasing the file
                }
            }
        }

        private static void DeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch (Exception ex)
            {
                Log.Error($"Deleting {path} failed", ex);
            }
        }
    }
}
