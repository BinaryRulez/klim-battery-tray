using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using KlimBatteryTray.Battery;
using KlimBatteryTray.Config;
using KlimBatteryTray.Hid;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Diagnostics
{
    /// <summary>
    /// Lists every HID collection with its reports, and runs each battery reader.
    /// Comparing two reports taken at different charge levels reveals the battery byte of an unknown receiver.
    /// </summary>
    internal static class DiagnosticReport
    {
        public static string FilePath => Path.Combine(AppInfo.DataDir, "diagnostic.txt");

        public static void WriteAndOpen()
        {
            string text = Build();
            Directory.CreateDirectory(AppInfo.DataDir);
            File.WriteAllText(FilePath, text, new UTF8Encoding(true));
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + FilePath + "\"") { UseShellExecute = true });
        }

        public static string Build()
        {
            var config = AppConfig.Current;
            var sb = new StringBuilder();
            sb.AppendLine($"{AppInfo.DisplayName} v{AppInfo.VersionText} - diagnostic - {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Windows {Environment.OSVersion.Version}, {(Environment.Is64BitOperatingSystem ? "64" : "32")}-bit");
            sb.AppendLine($"Config: {AppConfig.FilePath}");
            sb.AppendLine($"Filter: '{config.NameFilter}'  VID=0x{config.VendorId:X4} PID=0x{config.ProductId:X4}");
            sb.AppendLine();
            sb.AppendLine("Lines marked '*' match the configured device.");
            sb.AppendLine("Tip: run the diagnostic at two different charge levels and compare the reports of the");
            sb.AppendLine("VENDOR collections of the receiver: the byte that follows the battery level is your BatteryByteIndex.");
            sb.AppendLine();

            var devices = HidDevice.Enumerate();
            sb.AppendLine($"=== HID collections: {devices.Count} ===");
            sb.AppendLine();
            int index = 0;
            foreach (var d in devices)
            {
                index++;
                bool match = d.Matches(config.VendorId, config.ProductId, config.NameFilter);
                sb.AppendLine($"{(match ? "* " : "  ")}[{index}] VID=0x{d.VendorId:X4} PID=0x{d.ProductId:X4}  \"{d.Product}\"  ({d.Manufacturer})");
                sb.AppendLine("      " + d.Path);
                if (!d.CapsOk)
                {
                    sb.AppendLine();
                    continue;
                }
                sb.AppendLine($"      UsagePage=0x{d.UsagePage:X4} Usage=0x{d.Usage:X4} [{HidReports.UsageName(d.UsagePage, d.Usage)}]  " +
                              $"In={d.Caps.InputReportByteLength} Out={d.Caps.OutputReportByteLength} Feature={d.Caps.FeatureReportByteLength}  " +
                              $"Access={(d.ReadWrite ? "read/write" : "limited")}");

                var standard = StandardHidReader.TryDevice(d, out string source);
                if (standard != null) sb.AppendLine($"      >>> STANDARD BATTERY: {standard.Percent} %  [{source}]");

                DumpReports(d, sb);
                sb.AppendLine();
            }

            sb.AppendLine("=== Battery readers ===");
            var readers = new IBatteryReader[] { new CompxReader(), new VendorReader(), new StandardHidReader(), new BluetoothReader() };
            foreach (var reader in readers)
            {
                try
                {
                    var reading = reader.TryRead(config, out string detail);
                    sb.AppendLine(reading != null
                        ? $"{reader.Name,-10} {reading.Percent} % (raw {reading.Raw}, charging={reading.Charging}, {reading.Millivolts} mV)  {detail}"
                        : $"{reader.Name,-10} failed: {detail}");
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"{reader.Name,-10} error: {ex.Message}");
                }
            }
            return sb.ToString();
        }

        private static void DumpReports(HidDevice d, StringBuilder sb)
        {
            using (var h = d.Open(out _))
            {
                if (h.IsInvalid || !HidD_GetPreparsedData(h, out IntPtr preparsed)) return;
                try
                {
                    foreach (var cap in HidReports.GetValueCaps(preparsed, HidP_Feature, d.Caps.NumberFeatureValueCaps))
                        sb.AppendLine($"      feature cap: RID=0x{cap.ReportId:X2} page=0x{cap.UsagePage:X4} usage=0x{cap.UsageMin:X4}-0x{cap.UsageMax:X4} " +
                                      $"{cap.BitSize} bits x {cap.ReportCount} [{cap.LogicalMin}..{cap.LogicalMax}]");

                    if (d.Caps.FeatureReportByteLength > 0)
                    {
                        foreach (byte id in HidReports.GetReportIds(preparsed, HidP_Feature, d.Caps.NumberFeatureValueCaps, d.Caps.NumberFeatureButtonCaps))
                        {
                            var report = new byte[d.Caps.FeatureReportByteLength];
                            report[0] = id;
                            sb.AppendLine(HidD_GetFeature(h, report, report.Length)
                                ? $"      GetFeature  RID 0x{id:X2}: {HidReports.Hex(report, 64)}"
                                : $"      GetFeature  RID 0x{id:X2}: failed (Win32 error {Marshal.GetLastWin32Error()})");
                        }
                    }
                    if (d.Caps.InputReportByteLength > 0 && d.ReadWrite)
                    {
                        foreach (byte id in HidReports.GetReportIds(preparsed, HidP_Input, d.Caps.NumberInputValueCaps, d.Caps.NumberInputButtonCaps))
                        {
                            var report = new byte[d.Caps.InputReportByteLength];
                            report[0] = id;
                            sb.AppendLine(HidD_GetInputReport(h, report, report.Length)
                                ? $"      GetInput    RID 0x{id:X2}: {HidReports.Hex(report, 64)}"
                                : $"      GetInput    RID 0x{id:X2}: failed (Win32 error {Marshal.GetLastWin32Error()})");
                        }
                    }
                }
                finally
                {
                    HidD_FreePreparsedData(preparsed);
                }
            }
        }
    }
}
