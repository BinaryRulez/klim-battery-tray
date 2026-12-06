using System;
using KlimBatteryTray.Config;
using KlimBatteryTray.Hid;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Battery
{
    /// <summary>Standard HID battery usages (Battery Strength, State of Charge), when a receiver exposes them.</summary>
    internal sealed class StandardHidReader : IBatteryReader
    {
        private static readonly ushort[][] BatteryUsages =
        {
            new ushort[] { 0x06, 0x20 },   // Generic Device Controls / Battery Strength
            new ushort[] { 0x85, 0x65 },   // Battery System / AbsoluteStateOfCharge
            new ushort[] { 0x85, 0x64 },   // Battery System / RelativeStateOfCharge
        };

        public string Name => "HID";

        public BatteryReading TryRead(AppConfig config, out string detail)
        {
            detail = "no standard HID battery usage on the matching devices";
            foreach (var d in HidDevice.Enumerate())
            {
                if (!d.CapsOk || !d.Matches(config.VendorId, config.ProductId, config.NameFilter)) continue;
                if (d.UsagePage == 0x84 || d.UsagePage == 0x85) continue; // UPS
                var reading = TryDevice(d, out string source);
                if (reading != null)
                {
                    detail = source;
                    return reading;
                }
            }
            return null;
        }

        /// <summary>Also used by the Diagnostic on every device.</summary>
        public static BatteryReading TryDevice(HidDevice d, out string source)
        {
            source = "";
            if (!d.CapsOk) return null;
            using (var h = d.Open(out _))
            {
                if (h.IsInvalid || !HidD_GetPreparsedData(h, out IntPtr preparsed)) return null;
                try
                {
                    foreach (short type in new[] { HidP_Feature, HidP_Input })
                    {
                        int count = type == HidP_Feature ? d.Caps.NumberFeatureValueCaps : d.Caps.NumberInputValueCaps;
                        int len = type == HidP_Feature ? d.Caps.FeatureReportByteLength : d.Caps.InputReportByteLength;
                        if (len <= 0) continue;
                        foreach (var cap in HidReports.GetValueCaps(preparsed, type, count))
                        {
                            foreach (var usage in BatteryUsages)
                            {
                                if (cap.UsagePage != usage[0] || usage[1] < cap.UsageMin || usage[1] > cap.UsageMax) continue;
                                var report = new byte[len];
                                report[0] = cap.ReportId;
                                bool ok = type == HidP_Feature ? HidD_GetFeature(h, report, len) : HidD_GetInputReport(h, report, len);
                                if (!ok) continue;
                                if (HidP_GetUsageValue(type, cap.UsagePage, cap.LinkCollection, usage[1], out uint raw,
                                                       preparsed, report, len) != HIDP_STATUS_SUCCESS) continue;
                                source = $"HID {(type == HidP_Feature ? "feature" : "input")} page 0x{usage[0]:X2}/usage 0x{usage[1]:X2}, VID {d.VendorId:X4} PID {d.ProductId:X4}";
                                return new BatteryReading
                                {
                                    Raw = (int)raw,
                                    Percent = Scale((int)raw, cap.LogicalMin, cap.LogicalMax),
                                    Source = "HID",
                                };
                            }
                        }
                    }
                }
                finally
                {
                    HidD_FreePreparsedData(preparsed);
                }
            }
            return null;
        }

        private static int Scale(int raw, int min, int max)
        {
            int pct;
            if (max > min && max != 100) pct = (int)Math.Round((raw - min) * 100.0 / (max - min));
            else if (max <= min) pct = raw <= 100 ? raw : (int)Math.Round(raw * 100.0 / 255);
            else pct = raw;
            return Math.Max(0, Math.Min(100, pct));
        }
    }
}
