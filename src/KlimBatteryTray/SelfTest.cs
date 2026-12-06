using System;
using System.Collections.Generic;
using System.Linq;
using KlimBatteryTray.Battery;
using KlimBatteryTray.Config;
using KlimBatteryTray.Localization;
using KlimBatteryTray.UI;
using KlimBatteryTray.Update;

namespace KlimBatteryTray
{
    /// <summary>
    /// Checks that need no hardware (run by CI on Windows: KlimBatteryTray.exe --self-test).
    /// Prints one line per check and returns 0 when everything passes.
    /// </summary>
    internal static class SelfTest
    {
        public static int Run()
        {
            var failures = new List<string>();
            void Check(string name, bool ok)
            {
                Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
                if (!ok) failures.Add(name);
            }

            Check("version is set", AppInfo.Version > new Version(0, 0, 0));

            var missing = Strings.MissingKeys().ToList();
            Check("every text exists in English and French" + (missing.Count > 0 ? ": " + string.Join(", ", missing) : ""),
                  missing.Count == 0);
            foreach (var lang in new[] { "en", "fr" })
            {
                Strings.Apply(lang);
                Check($"[{lang}] formatted texts", Strings.T("menu.interval", 60).Contains("60") &&
                                                   Strings.T("status.level", 70).Contains("70"));
            }

            byte[] request = CompxReader.BuildRequest();
            Check("Compx request = 08 04 00...00 49", request.Length == 17 && request[0] == 0x08 && request[1] == 0x04 &&
                                                   request[16] == 0x49 && request.Skip(2).Take(14).All(b => b == 0));
            byte[] answer = { 0x09, 0x04, 0, 0, 0, 0x02, 0x07, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0x41 };
            Check("Compx answer recognized", CompxReader.IsBatteryAnswer(answer));
            Check("Compx other frames ignored", !CompxReader.IsBatteryAnswer(new byte[] { 0x09, 0, 0, 0, 0, 0, 0, 0, 0, 0 }));

            var defaults = AppConfig.Parse(new string[0]);
            Check("default device = 260D:1026, multiplier 10",
                  defaults.VendorId == 0x260D && defaults.ProductId == 0x1026 && defaults.CompxMultiplier == 10);
            var fromFile = AppConfig.Parse(AppConfig.DefaultFileText.Split('\n'));
            Check("default config.ini = built-in defaults",
                  fromFile.VendorId == defaults.VendorId && fromFile.ProductId == defaults.ProductId &&
                  fromFile.NameFilter == defaults.NameFilter && fromFile.CompxEnabled && fromFile.CompxTimeoutMs == defaults.CompxTimeoutMs &&
                  fromFile.CompxMultiplier == defaults.CompxMultiplier && !fromFile.VendorEnabled &&
                  fromFile.VendorBatteryByteIndex == defaults.VendorBatteryByteIndex && fromFile.StaleMinutes == defaults.StaleMinutes);
            var parsed = AppConfig.Parse(new[]
            {
                "[Device]", "VendorId = 0x1234 ; comment", "[Compx]", "Multiplier = 1",
                "[Vendor]", "Enabled = true", "RequestBytes = 05 0x01,00",
            });
            Check("config.ini parsing", parsed.VendorId == 0x1234 && parsed.CompxMultiplier == 1 && parsed.VendorEnabled &&
                                        parsed.VendorRequestBytes.SequenceEqual(new byte[] { 5, 1, 0 }));

            Check("color thresholds",
                  BatteryStyle.For(70).Background == BatteryStyle.Green &&
                  BatteryStyle.For(60).Background == BatteryStyle.Yellow &&
                  BatteryStyle.For(50).Background == BatteryStyle.Orange && !BatteryStyle.For(50).Blink &&
                  BatteryStyle.For(49).Blink && BatteryStyle.For(-1).Background == BatteryStyle.Gray);

            Check("release tag parsing", Updater.TryParseVersion("v1.2.3", out Version v) && v == new Version(1, 2, 3) &&
                                         !Updater.TryParseVersion("latest", out _));
            Check("SHA256SUMS parsing",
                  Updater.FindHash("abc123  KlimBatteryTray.exe\ndef456  install.ps1\n", "KlimBatteryTray.exe") == "abc123");

            Console.WriteLine(failures.Count == 0 ? "All checks passed." : $"{failures.Count} check(s) failed.");
            return failures.Count == 0 ? 0 : 1;
        }
    }
}
