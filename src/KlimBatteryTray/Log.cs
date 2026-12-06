using System;
using System.IO;
using System.Text;

namespace KlimBatteryTray
{
    /// <summary>Tiny append-only log in %LOCALAPPDATA%\KlimBatteryTray\log.txt (rotated at 512 KB).</summary>
    internal static class Log
    {
        private const long MaxBytes = 512 * 1024;
        private static readonly object Gate = new object();

        public static string FilePath => Path.Combine(AppInfo.DataDir, "log.txt");

        public static void Info(string message) => Write("INFO ", message);

        public static void Error(string message, Exception ex = null) =>
            Write("ERROR", ex == null ? message : message + " : " + ex);

        private static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppInfo.DataDir);
                    var file = new FileInfo(FilePath);
                    if (file.Exists && file.Length > MaxBytes)
                    {
                        string old = FilePath + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath,
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} [v{AppInfo.VersionText}] {message}{Environment.NewLine}",
                        Encoding.UTF8);
                }
            }
            catch (Exception)
            {
                // Logging must never break the application.
            }
        }
    }
}
