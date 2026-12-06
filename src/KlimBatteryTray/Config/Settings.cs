using System;
using System.Globalization;
using Microsoft.Win32;

namespace KlimBatteryTray.Config
{
    /// <summary>User choices made from the tray menu, stored in HKCU\Software\KlimBatteryTray.</summary>
    internal static class Settings
    {
        public const int MinPollSeconds = 2;
        public const int MaxPollSeconds = 86400;
        public const int DefaultPollSeconds = 60;

        public static int PollSeconds
        {
            get
            {
                int v = ReadInt("PollSeconds", DefaultPollSeconds);
                return v >= MinPollSeconds && v <= MaxPollSeconds ? v : DefaultPollSeconds;
            }
            set => WriteInt("PollSeconds", Math.Max(MinPollSeconds, Math.Min(MaxPollSeconds, value)));
        }

        /// <summary>"" = follow the Windows display language, otherwise "en" or "fr".</summary>
        public static string Language
        {
            get => ReadString("Language", "");
            set => WriteString("Language", value ?? "");
        }

        public static bool AutoCheckUpdates
        {
            get => ReadInt("AutoCheckUpdates", 1) != 0;
            set => WriteInt("AutoCheckUpdates", value ? 1 : 0);
        }

        public static DateTime LastUpdateCheckUtc
        {
            get
            {
                string s = ReadString("LastUpdateCheckUtc", "");
                return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime d)
                    ? d : DateTime.MinValue;
            }
            set => WriteString("LastUpdateCheckUtc", value.ToString("o", CultureInfo.InvariantCulture));
        }

        public static bool HasValue(string name)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(AppInfo.SettingsRegistryKey))
                return key?.GetValue(name) != null;
        }

        public static void DeleteAll()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(AppInfo.SettingsRegistryKey, false);
            }
            catch (Exception ex)
            {
                Log.Error("Deleting settings failed", ex);
            }
        }

        private static int ReadInt(string name, int fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppInfo.SettingsRegistryKey))
                {
                    object v = key?.GetValue(name);
                    return v is int i ? i : fallback;
                }
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static string ReadString(string name, string fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AppInfo.SettingsRegistryKey))
                    return key?.GetValue(name) as string ?? fallback;
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static void WriteInt(string name, int value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AppInfo.SettingsRegistryKey))
                    key?.SetValue(name, value, RegistryValueKind.DWord);
            }
            catch (Exception ex)
            {
                Log.Error($"Saving setting {name} failed", ex);
            }
        }

        private static void WriteString(string name, string value)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(AppInfo.SettingsRegistryKey))
                    key?.SetValue(name, value, RegistryValueKind.String);
            }
            catch (Exception ex)
            {
                Log.Error($"Saving setting {name} failed", ex);
            }
        }
    }
}
