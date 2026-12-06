using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using KlimBatteryTray.Diagnostics;
using KlimBatteryTray.Install;
using KlimBatteryTray.Localization;
using KlimBatteryTray.UI;
using static KlimBatteryTray.Localization.Strings;

namespace KlimBatteryTray
{
    /// <summary>
    /// Command line:
    ///   (none)            from the install folder: run in the tray; from anywhere else: install, then run
    ///   --install         install / repair silently, then run (used by install.ps1)
    ///   --update          same, after a download from the tray menu
    ///   --no-launch       with --install / --update: do not start the tray afterwards
    ///   --uninstall       remove everything (Installed apps); add --quiet for no message
    ///   --run             run in the tray from the current location, without installing
    ///   --demo            cycle through levels to preview the colors (no autostart)
    ///   --simulate N      show a fixed level N (no autostart)
    ///   --diag            write the diagnostic report and open it
    ///   --self-test       internal checks, exit code 0 = OK (used by CI)
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var arguments = args.Select(a => a.Trim().ToLowerInvariant()).ToList();
            bool Has(string name) => arguments.Contains(name);

            if (Has("--self-test")) return SelfTest.Run();

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Fatal(e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Fatal(e.ExceptionObject as Exception);
            Strings.Initialize();

            bool quiet = Has("--quiet");
            try
            {
                if (Has("--uninstall"))
                {
                    Installer.Uninstall();
                    if (!quiet) Message(T("uninstall.done", AppInfo.DisplayName), MessageBoxIcon.Information);
                    return 0;
                }

                if (Has("--diag"))
                {
                    DiagnosticReport.WriteAndOpen();
                    return 0;
                }

                var options = new TrayOptions
                {
                    Demo = Has("--demo"),
                    Simulate = ParseSimulate(arguments),
                    JustInstalled = Has("--installed"),
                    JustUpdated = Has("--updated"),
                };

                bool install = Has("--install") || Has("--update");
                if (!install && !options.IsTest && !Has("--run") && !AppInfo.IsRunningInstalled)
                    install = true;   // double-click on the downloaded exe

                if (install)
                {
                    Installer.Install(isUpdate: Has("--update"), launch: !Has("--no-launch"));
                    return 0;
                }

                return RunTray(options);
            }
            catch (Exception ex)
            {
                Log.Error("Fatal error", ex);
                string key = Has("--uninstall") ? "uninstall.failed" : Has("--install") || Has("--update") || !AppInfo.IsRunningInstalled
                    ? "install.failed" : "diagnostic.failed";
                if (!quiet) Message(T(key, ex.Message), MessageBoxIcon.Error);
                return 1;
            }
        }

        private static int RunTray(TrayOptions options)
        {
            if (!options.IsTest) LegacyMigration.Run();
            using (var instance = new SingleInstance(options.IsTest))
            {
                if (!instance.AcquireReplacingExisting()) return 2;
                using (var app = new TrayApplication(options, instance))
                    Application.Run(app);
            }
            Log.Info("Stopped");
            return 0;
        }

        private static int ParseSimulate(System.Collections.Generic.List<string> arguments)
        {
            int i = arguments.IndexOf("--simulate");
            if (i < 0) return -1;
            if (i + 1 < arguments.Count &&
                int.TryParse(arguments[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                return Math.Max(0, Math.Min(100, value));
            return 35;
        }

        private static void Message(string text, MessageBoxIcon icon) =>
            MessageBox.Show(text, AppInfo.DisplayName, MessageBoxButtons.OK, icon);

        private static int fatalShown;

        private static void Fatal(Exception ex)
        {
            Log.Error("Unhandled exception", ex);
            if (Interlocked.Exchange(ref fatalShown, 1) == 0)
                Message(T("error.unexpected", ex?.Message, Log.FilePath), MessageBoxIcon.Error);
            Environment.Exit(3);
        }
    }
}
