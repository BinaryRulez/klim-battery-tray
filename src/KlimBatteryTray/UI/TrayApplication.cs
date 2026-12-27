using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using BinaryRulez;
using KlimBatteryTray.Battery;
using KlimBatteryTray.Config;
using KlimBatteryTray.Diagnostics;
using KlimBatteryTray.Install;
using KlimBatteryTray.Localization;
using KlimBatteryTray.Update;
using static KlimBatteryTray.Localization.Strings;

namespace KlimBatteryTray.UI
{
    /// <summary>Options of a tray session (from the command line).</summary>
    internal sealed class TrayOptions
    {
        public bool Demo;
        public int Simulate = -1;
        public bool JustInstalled;
        public bool JustUpdated;

        public bool IsTest => Demo || Simulate >= 0;
    }

    /// <summary>The notification-area icon, its menu and the periodic battery reading.</summary>
    internal sealed class TrayApplication : ApplicationContext
    {
        private static readonly int[] DemoValues = { 100, 85, 70, 69, 65, 61, 60, 55, 51, 50, 45, 40, 39, 25, 10, 3 };
        private static readonly TimeSpan UpdateCheckPeriod = TimeSpan.FromHours(24);

        private readonly TrayOptions options;
        private readonly SingleInstance instance;
        private readonly BatteryService battery = new BatteryService();
        private readonly IconRenderer icons = new IconRenderer();

        private readonly NotifyIcon notify = new NotifyIcon();
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly ToolStripMenuItem miVersion = new ToolStripMenuItem { Enabled = false };
        private readonly ToolStripMenuItem miStatus = new ToolStripMenuItem { Enabled = false };
        private readonly ToolStripMenuItem miRefresh = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miInterval = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miLanguage = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miLanguageSystem = new ToolStripMenuItem { Tag = "" };
        private readonly ToolStripMenuItem miAutoUpdate = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miDiagnostic = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miConfig = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miAbout = new ToolStripMenuItem();
        private readonly ToolStripMenuItem miQuit = new ToolStripMenuItem();

        private readonly Timer pollTimer = new Timer();
        private readonly Timer blinkTimer = new Timer { Interval = 500 };
        private readonly Timer quitTimer = new Timer { Interval = 500 };
        private readonly Timer updateTimer = new Timer { Interval = 60 * 1000 };

        private int percent = -1;
        private string source = "";
        private bool charging;
        private bool stale;
        private DateTime lastOk = DateTime.MinValue;
        private bool blinkOn;
        private bool reading;
        private int demoIndex;
        private bool exiting;
        private IntervalDialog intervalDialog;
        private readonly UpdateMenu updates;

        public TrayApplication(TrayOptions options, SingleInstance instance)
        {
            this.options = options;
            this.instance = instance;

            updates = new UpdateMenu(notify, AppInfo.DisplayName, AppInfo.Version, FindUpdate, () => CurrentLanguage == "fr") { LogError = Log.Error };
            BuildMenu();
            notify.ContextMenuStrip = menu;
            notify.DoubleClick += (s, e) => RefreshBattery();

            pollTimer.Interval = options.Demo ? 1500 : Settings.PollSeconds * 1000;
            pollTimer.Tick += (s, e) => RefreshBattery();
            blinkTimer.Tick += (s, e) =>
            {
                blinkOn = !blinkOn;
                UpdateDisplay();
            };
            quitTimer.Tick += (s, e) =>
            {
                if (!instance.QuitRequested.WaitOne(0)) return;
                Log.Info("Closing: replaced by a new instance");
                Exit(keepAutostart: true);
            };
            updateTimer.Tick += (s, e) => AutoCheckForUpdate();

            ApplyTexts();
            UpdateDisplay();
            notify.Visible = true;

            if (!options.IsTest)
            {
                Autostart.Enable(AppInfo.CurrentExe);   // "Quit" disables it; starting again re-enables it
                updateTimer.Start();
            }
            quitTimer.Start();
            pollTimer.Start();

            if (options.JustInstalled) Balloon(T("balloon.installed", AppInfo.DisplayName));
            else if (options.JustUpdated) Balloon(T("balloon.updated", AppInfo.VersionText));

            Log.Info($"Started ({(options.IsTest ? "test mode" : AppInfo.CurrentExe)}), interval {pollTimer.Interval / 1000} s, language {CurrentLanguage}");
            RefreshBattery();
        }

        // ------------------------------------------------------------------ menu

        private void BuildMenu()
        {
            miRefresh.Click += (s, e) => RefreshBattery();
            miInterval.Click += (s, e) => ShowIntervalDialog();

            miLanguageSystem.Click += OnLanguageClick;
            miLanguage.DropDownItems.Add(miLanguageSystem);
            miLanguage.DropDownItems.Add(new ToolStripSeparator());
            foreach (var lang in Supported)
            {
                var item = new ToolStripMenuItem(lang.Value) { Tag = lang.Key };
                item.Click += OnLanguageClick;
                miLanguage.DropDownItems.Add(item);
            }

            miAutoUpdate.Click += (s, e) =>
            {
                Settings.AutoCheckUpdates = !Settings.AutoCheckUpdates;
                ApplyTexts();
            };
            miDiagnostic.Click += async (s, e) => await RunDiagnosticAsync();
            miConfig.Click += (s, e) => OpenConfig();
            miAbout.Click += (s, e) => Open(AppInfo.RepoUrl);
            miQuit.Click += (s, e) => Exit(keepAutostart: false);

            menu.Items.AddRange(new ToolStripItem[]
            {
                miVersion, miStatus, new ToolStripSeparator(),
                miRefresh, miInterval, miLanguage, new ToolStripSeparator(),
            });
            if (!options.IsTest)
            {
                updates.AddTo(menu.Items);
                menu.Items.Add(miAutoUpdate);
            }
            menu.Items.AddRange(new ToolStripItem[] { miDiagnostic, miConfig, miAbout, new ToolStripSeparator(), miQuit });
        }

        /// <summary>(Re)applies every text after a language change.</summary>
        private void ApplyTexts()
        {
            miVersion.Text = T("menu.version", AppInfo.DisplayName, AppInfo.VersionText) + (options.IsTest ? T("menu.test") : "");
            miRefresh.Text = T("menu.refresh");
            miInterval.Text = T("menu.interval", Settings.PollSeconds);
            miLanguage.Text = T("menu.language");
            miLanguageSystem.Text = T("menu.language.system", NativeName(SystemLanguage));
            string choice = Settings.Language;
            foreach (ToolStripItem item in miLanguage.DropDownItems)
                if (item is ToolStripMenuItem mi) mi.Checked = (string)mi.Tag == choice;
            updates.RefreshTexts();
            miAutoUpdate.Text = T("menu.update.auto");
            miAutoUpdate.Checked = Settings.AutoCheckUpdates;
            miDiagnostic.Text = T("menu.diagnostic");
            miConfig.Text = T("menu.config");
            miAbout.Text = T("menu.about");
            miQuit.Text = options.IsTest ? T("menu.quit.test") : T("menu.quit");
            UpdateDisplay();
        }

        private void OnLanguageClick(object sender, EventArgs e)
        {
            string code = (string)((ToolStripMenuItem)sender).Tag;
            Settings.Language = code;
            Strings.Apply(code);
            ApplyTexts();
            Log.Info($"Language: {(code == "" ? "system" : code)} → {CurrentLanguage}");
        }

        // ------------------------------------------------------------------ battery

        private async void RefreshBattery()
        {
            if (reading || exiting) return;
            reading = true;
            try
            {
                BatteryReading result;
                if (options.Demo)
                {
                    result = new BatteryReading { Percent = DemoValues[demoIndex], Source = T("source.demo") };
                    demoIndex = (demoIndex + 1) % DemoValues.Length;
                }
                else if (options.Simulate >= 0)
                {
                    result = new BatteryReading { Percent = Math.Min(100, options.Simulate), Source = T("source.simulation") };
                }
                else
                {
                    result = await Task.Run(() => battery.Read());
                    if (result == null) Log.Info("No reading: " + string.Join(" | ", battery.LastFailures));
                }
                if (exiting) return;

                int stalenessLimit = AppConfig.Current.StaleMinutes;
                if (result != null)
                {
                    percent = result.Percent;
                    source = result.Source;
                    charging = result.Charging;
                    lastOk = DateTime.Now;
                    stale = false;
                }
                else if (percent >= 0 && (DateTime.Now - lastOk).TotalMinutes < stalenessLimit)
                {
                    stale = true;
                }
                else
                {
                    percent = -1;
                    source = "";
                    charging = false;
                }
                UpdateDisplay();
                icons.Trim(DisplayText);
            }
            catch (Exception ex)
            {
                Log.Error("Battery refresh failed", ex);
            }
            finally
            {
                reading = false;
            }
        }

        private string DisplayText => percent < 0 ? "?" : percent.ToString(Culture);

        private void UpdateDisplay()
        {
            if (exiting) return;
            var style = BatteryStyle.For(percent);
            var background = style.Blink && blinkOn ? style.BlinkBackground : style.Background;
            var icon = icons.Get(DisplayText, background, style.Foreground);
            if (!ReferenceEquals(notify.Icon, icon)) notify.Icon = icon;
            if (blinkTimer.Enabled != style.Blink) blinkTimer.Enabled = style.Blink;

            string line;
            string tip;
            if (percent >= 0)
            {
                line = T("status.level", percent) + (charging ? T("status.charging") : "") + (stale ? T("status.stale") : "");
                tip = line + "\n" + T("status.updated", lastOk);
            }
            else
            {
                line = T("status.unknown");
                tip = line + "\n" + T("status.unknown.hint");
            }
            notify.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;   // NotifyIcon limit
            miStatus.Text = line + (source.Length > 0 ? $"  [{source}]" : "");
        }

        // ------------------------------------------------------------------ interval

        private void ShowIntervalDialog()
        {
            if (intervalDialog != null)
            {
                intervalDialog.Activate();
                return;
            }
            using (intervalDialog = new IntervalDialog(Settings.PollSeconds))
            {
                try
                {
                    if (intervalDialog.ShowDialog() == DialogResult.OK && !exiting) SetInterval(intervalDialog.Seconds);
                }
                finally
                {
                    intervalDialog = null;
                }
            }
        }

        private void SetInterval(int seconds)
        {
            Settings.PollSeconds = seconds;
            if (!options.Demo)
            {
                pollTimer.Stop();
                pollTimer.Interval = seconds * 1000;
                pollTimer.Start();
            }
            ApplyTexts();
            Log.Info($"Refresh interval: {seconds} s");
            RefreshBattery();
        }

        // ------------------------------------------------------------------ updates

        private async void AutoCheckForUpdate()
        {
            if (!Settings.AutoCheckUpdates || updates.Available != null) return;
            if (DateTime.UtcNow - Settings.LastUpdateCheckUtc < UpdateCheckPeriod) return;
            // An update that is waiting is looked up again at the next start, so that it comes back to the menu.
            if (await updates.Search(false) && updates.Available == null) Settings.LastUpdateCheckUtc = DateTime.UtcNow;
        }

        private static AppUpdate FindUpdate()
        {
            var latest = Updater.GetLatest();
            // The new version closes this instance through the quit event.
            return Updater.IsNewer(latest) ? new AppUpdate(latest.Version, () => Updater.DownloadAndRun(latest)) : null;
        }

        // ------------------------------------------------------------------ tools

        private async Task RunDiagnosticAsync()
        {
            try
            {
                await Task.Run(() => DiagnosticReport.WriteAndOpen());
            }
            catch (Exception ex)
            {
                Log.Error("Diagnostic failed", ex);
                Balloon(T("diagnostic.failed", ex.Message), ToolTipIcon.Error);
            }
        }

        private static void OpenConfig()
        {
            AppConfig.EnsureFileExists();
            Open("notepad.exe", "\"" + AppConfig.FilePath + "\"");
        }

        private static void Open(string target, string arguments = null)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target, arguments ?? "") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Error($"Opening {target} failed", ex);
            }
        }

        private void Balloon(string text, ToolTipIcon icon = ToolTipIcon.Info)
        {
            if (!exiting) updates.Notify(AppInfo.DisplayName, text, icon);
        }

        // ------------------------------------------------------------------ exit

        /// <param name="keepAutostart">true when a newer instance takes over; false for "Quit".</param>
        private void Exit(bool keepAutostart)
        {
            if (exiting) return;
            if (!keepAutostart && !options.IsTest) Autostart.Disable();
            intervalDialog?.Close();
            exiting = true;
            ExitThread();
        }

        protected override void ExitThreadCore()
        {
            exiting = true;
            pollTimer.Stop();
            blinkTimer.Stop();
            quitTimer.Stop();
            updateTimer.Stop();
            notify.Visible = false;
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                pollTimer.Dispose();
                blinkTimer.Dispose();
                quitTimer.Dispose();
                updateTimer.Dispose();
                notify.Dispose();
                updates.Dispose();
                menu.Dispose();
                icons.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
