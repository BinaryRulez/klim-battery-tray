using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using KlimBatteryTray.Config;
using KlimBatteryTray.Hid;
using Microsoft.Win32.SafeHandles;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Battery
{
    /// <summary>
    /// Compx 2.4 GHz receivers (KLIM Blaze Pro, DAREU A950…).
    /// Request : 08 04 00 … 00 CS (17 bytes, all bytes sum to 0x55) on collection FF02:0002,
    ///           as an output report when the collection has one, otherwise as a feature report.
    /// Answer  : input report 09 (or 08) 04 … on FF01:0000 (or FF02);
    ///           [6] = level, [7] = charging, [8..9] = millivolts (big endian).
    /// See docs/PROTOCOL.md.
    /// </summary>
    internal sealed class CompxReader : IBatteryReader
    {
        public const int FrameLength = 17;
        public const byte RequestReportId = 0x08;
        public const byte BatteryCommand = 0x04;
        public const byte FrameSum = 0x55;

        public string Name => "Compx";

        public BatteryReading TryRead(AppConfig config, out string detail)
        {
            if (!config.CompxEnabled)
            {
                detail = "disabled in config.ini";
                return null;
            }

            int raw = Query(config, out bool charging, out int millivolts, out detail);
            if (raw <= 0) return null;
            return new BatteryReading
            {
                Raw = raw,
                Percent = Math.Min(100, raw * Math.Max(1, config.CompxMultiplier)),
                Charging = charging,
                Millivolts = millivolts,
                Source = Name,
            };
        }

        public static byte[] BuildRequest()
        {
            var frame = new byte[FrameLength];
            frame[0] = RequestReportId;
            frame[1] = BatteryCommand;
            int sum = 0;
            for (int i = 0; i < FrameLength - 1; i++) sum += frame[i];
            frame[FrameLength - 1] = (byte)((FrameSum - sum) & 0xFF);   // = 0x49
            return frame;
        }

        public static bool IsBatteryAnswer(byte[] r) =>
            r != null && r.Length >= 10 && (r[0] == 0x08 || r[0] == 0x09) && r[1] == BatteryCommand && r[6] > 0 && r[6] <= 100;

        /// <summary>Returns the raw level (0 = no answer).</summary>
        private static int Query(AppConfig config, out bool charging, out int millivolts, out string detail)
        {
            charging = false;
            millivolts = 0;

            var devices = HidDevice.Enumerate()
                .Where(d => d.CapsOk && d.Matches(config.VendorId, config.ProductId, config.NameFilter))
                .ToList();
            var request = devices.FirstOrDefault(d => d.UsagePage == 0xFF02 && d.Usage == 0x0002);
            if (request == null)
            {
                detail = "Compx receiver not found (no FF02:0002 collection)";
                return 0;
            }

            // Collections that may carry the answer: FF01 first (260D variant), then FF02.
            var answers = devices.Where(d => d.UsagePage == 0xFF01 && d.Caps.InputReportByteLength >= 10)
                .Concat(devices.Where(d => d.UsagePage == 0xFF02 && d.Caps.InputReportByteLength >= 10))
                .ToList();

            var handles = new List<(SafeFileHandle Handle, int Length)>();
            try
            {
                // 1) Open the answer collections BEFORE sending: Windows only queues reports
                //    received after a handle is opened.
                foreach (var d in answers)
                {
                    var h = d.Open(out bool rw, overlapped: true);
                    if (h.IsInvalid || !rw)
                    {
                        h.Dispose();
                        continue;
                    }
                    HidD_FlushQueue(h);
                    handles.Add((h, d.Caps.InputReportByteLength));
                }

                using (var hq = request.Open(out _))
                {
                    if (hq.IsInvalid)
                    {
                        detail = "cannot open collection FF02:0002";
                        return 0;
                    }

                    // 2) Send the request.
                    byte[] frame = BuildRequest();
                    bool sent = false;
                    int error = 0;
                    if (request.Caps.OutputReportByteLength >= FrameLength)
                    {
                        var f = Pad(frame, request.Caps.OutputReportByteLength);
                        sent = HidD_SetOutputReport(hq, f, f.Length);
                        if (!sent) error = Marshal.GetLastWin32Error();
                    }
                    if (!sent && request.Caps.FeatureReportByteLength >= FrameLength)
                    {
                        var f = Pad(frame, request.Caps.FeatureReportByteLength);
                        sent = HidD_SetFeature(hq, f, f.Length);
                        if (!sent) error = Marshal.GetLastWin32Error();
                    }
                    if (!sent)
                    {
                        detail = $"request refused (Win32 error {error})";
                        return 0;
                    }

                    // 3) Wait for the answer (input report).
                    var seen = new List<string>();
                    foreach (var (handle, length) in handles)
                    {
                        DateTime deadline = DateTime.UtcNow.AddMilliseconds(config.CompxTimeoutMs);
                        while (DateTime.UtcNow < deadline)
                        {
                            int left = (int)(deadline - DateTime.UtcNow).TotalMilliseconds;
                            byte[] r = HidReports.ReadInput(handle, length, Math.Max(1, left));
                            if (r == null) break;
                            if (IsBatteryAnswer(r)) return Parse(r, out charging, out millivolts, out detail);
                            if (seen.Count < 4) seen.Add(HidReports.Hex(r));
                        }
                    }

                    // 4) Some variants answer in the feature report itself.
                    if (request.Caps.FeatureReportByteLength >= 10)
                    {
                        var f = new byte[request.Caps.FeatureReportByteLength];
                        f[0] = RequestReportId;
                        if (HidD_GetFeature(hq, f, f.Length))
                        {
                            if (IsBatteryAnswer(f)) return Parse(f, out charging, out millivolts, out detail);
                            seen.Add("feature 08: " + HidReports.Hex(f));
                        }
                    }

                    detail = "request sent but no battery answer (mouse asleep or off?)" +
                             (seen.Count > 0 ? "; received: " + string.Join(" | ", seen) : "");
                    return 0;
                }
            }
            finally
            {
                foreach (var (handle, _) in handles) handle.Dispose();
            }
        }

        private static int Parse(byte[] r, out bool charging, out int millivolts, out string detail)
        {
            int sum = 0;
            for (int i = 0; i < Math.Min(FrameLength, r.Length); i++) sum += r[i];
            charging = r[7] != 0;
            int mv = (r[8] << 8) | r[9];
            millivolts = mv >= 2800 && mv <= 4500 ? mv : 0;
            detail = "answer: " + HidReports.Hex(r) +
                     ((sum & 0xFF) == FrameSum ? "  (checksum OK)" : $"  (sum 0x{sum & 0xFF:X2})");
            return r[6];
        }

        private static byte[] Pad(byte[] frame, int length)
        {
            var padded = new byte[Math.Max(length, frame.Length)];
            Array.Copy(frame, padded, frame.Length);
            return padded;
        }
    }
}
