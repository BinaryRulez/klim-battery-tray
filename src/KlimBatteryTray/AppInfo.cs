using System;
using System.IO;
using System.Reflection;

namespace KlimBatteryTray
{
    /// <summary>Names, version and well-known locations of the application.</summary>
    internal static class AppInfo
    {
        public const string DisplayName = "KLIM Battery Tray";
        public const string Id = "KlimBatteryTray";             // registry keys, mutex, autostart value
        public const string ExeName = "KlimBatteryTray.exe";
        public const string Publisher = "BinaryRulez";
        public const string RepoOwner = "BinaryRulez";
        public const string RepoName = "klim-battery-tray";

        public static string RepoUrl => $"https://github.com/{RepoOwner}/{RepoName}";

        public static Version Version
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }

        public static string VersionText => Version.ToString(3);

        /// <summary>Per-user install folder: %LOCALAPPDATA%\Programs\KlimBatteryTray (no admin rights needed).</summary>
        public static string InstallDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Id);

        public static string InstalledExe => Path.Combine(InstallDir, ExeName);

        /// <summary>Configuration, log and diagnostic files: %LOCALAPPDATA%\KlimBatteryTray.</summary>
        public static string DataDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Id);

        public static string CurrentExe => Path.GetFullPath(Assembly.GetExecutingAssembly().Location);

        public static bool IsRunningInstalled => SamePath(CurrentExe, InstalledExe);

        public const string SettingsRegistryKey = @"Software\" + Id;
        public const string UninstallRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Id;
        public const string RunRegistryKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool SamePath(string a, string b)
        {
            try
            {
                return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'),
                                     StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
