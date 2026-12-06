using System;
using System.Runtime.InteropServices;
using System.Threading;
using KlimBatteryTray.Config;
using KlimBatteryTray.Hid;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Battery
{
    /// <summary>
    /// Generic, configurable request/response protocol ([Vendor] section of config.ini),
    /// for receivers whose battery byte was found with the Diagnostic or a USB capture.
    /// </summary>
    internal sealed class VendorReader : IBatteryReader
    {
        public string Name => "Vendor";

        public BatteryReading TryRead(AppConfig config, out string detail)
        {
            detail = "disabled in config.ini";
            if (!config.VendorEnabled) return null;

            int requestType = Is(config.VendorRequestType, "Feature") ? 1 : Is(config.VendorRequestType, "Output") ? 2 : 0;
            bool readInput = Is(config.VendorReadType, "Input");
            detail = "no matching HID collection";

            foreach (var d in HidDevice.Enumerate())
            {
                if (!d.CapsOk || !d.Matches(config.VendorId, config.ProductId, config.NameFilter)) continue;
                if (config.VendorUsagePage != 0 && d.UsagePage != config.VendorUsagePage) continue;

                using (var h = d.Open(out _))
                {
                    if (h.IsInvalid) continue;

                    byte[] request = config.VendorRequestBytes;
                    if (requestType != 0 && request.Length > 0)
                    {
                        int outLen = requestType == 2 ? d.Caps.OutputReportByteLength : d.Caps.FeatureReportByteLength;
                        var req = new byte[Math.Max(outLen, request.Length)];
                        Array.Copy(request, req, request.Length);
                        bool sent = requestType == 2 ? HidD_SetOutputReport(h, req, req.Length) : HidD_SetFeature(h, req, req.Length);
                        if (!sent)
                        {
                            detail = $"request refused (Win32 error {Marshal.GetLastWin32Error()})";
                            continue;
                        }
                        if (config.VendorDelayMs > 0) Thread.Sleep(config.VendorDelayMs);
                    }

                    int len = config.VendorReadLength > 0
                        ? config.VendorReadLength
                        : readInput ? d.Caps.InputReportByteLength : d.Caps.FeatureReportByteLength;
                    if (len <= 0)
                    {
                        detail = "report length is zero";
                        continue;
                    }

                    var report = new byte[len];
                    report[0] = (byte)config.VendorReadReportId;
                    bool ok = readInput ? HidD_GetInputReport(h, report, len) : HidD_GetFeature(h, report, len);
                    if (!ok)
                    {
                        detail = $"read refused (Win32 error {Marshal.GetLastWin32Error()})";
                        continue;
                    }
                    if (config.VendorBatteryByteIndex < 0 || config.VendorBatteryByteIndex >= len)
                    {
                        detail = $"BatteryByteIndex out of range ({len} bytes)";
                        return null;
                    }

                    detail = "answer: " + HidReports.Hex(report);
                    int raw = report[config.VendorBatteryByteIndex];
                    return new BatteryReading
                    {
                        Raw = raw,
                        Percent = Math.Max(0, Math.Min(100, (int)Math.Round(raw * 100.0 / config.VendorRawMax))),
                        Source = Name,
                    };
                }
            }
            return null;
        }

        private static bool Is(string a, string b) => string.Equals(a?.Trim(), b, StringComparison.OrdinalIgnoreCase);
    }
}
