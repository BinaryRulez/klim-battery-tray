using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace KlimBatteryTray.Config
{
    /// <summary>
    /// Advanced, hand-editable settings stored in %LOCALAPPDATA%\KlimBatteryTray\config.ini.
    /// The file is created with documented defaults on first run and re-read whenever it changes.
    /// </summary>
    internal sealed class AppConfig
    {
        // [Device]
        public string NameFilter = "KLIM|Blaze";
        public int VendorId = 0x260D;   // "Compx 2.4G Wireless Receiver" of the KLIM Blaze Pro
        public int ProductId = 0x1026;

        // [Compx]
        public bool CompxEnabled = true;
        public int CompxTimeoutMs = 700;
        public int CompxMultiplier = 10;   // the Blaze Pro reports tens (7 = 70 %)

        // [Vendor] generic request/response protocol, disabled by default
        public bool VendorEnabled;
        public int VendorUsagePage = 0xFF00;
        public string VendorRequestType = "None";   // None | Feature | Output
        public byte[] VendorRequestBytes = new byte[0];
        public int VendorDelayMs = 30;
        public string VendorReadType = "Feature";   // Feature | Input
        public int VendorReadReportId;
        public int VendorReadLength;
        public int VendorBatteryByteIndex = 1;
        public int VendorRawMax = 100;

        // [Display]
        public int StaleMinutes = 180;

        public static string FilePath => Path.Combine(AppInfo.DataDir, "config.ini");

        private static AppConfig cached;
        private static DateTime cachedStamp;
        private static readonly object Gate = new object();

        /// <summary>Returns the current configuration, creating or reloading the file as needed.</summary>
        public static AppConfig Current
        {
            get
            {
                lock (Gate)
                {
                    try
                    {
                        if (!File.Exists(FilePath)) WriteDefaults();
                        DateTime stamp = File.GetLastWriteTimeUtc(FilePath);
                        if (cached == null || stamp != cachedStamp)
                        {
                            cached = Parse(File.ReadAllLines(FilePath, Encoding.UTF8));
                            cachedStamp = stamp;
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error("Reading config.ini failed, using defaults", ex);
                        cached = cached ?? new AppConfig();
                    }
                    return cached;
                }
            }
        }

        public static void EnsureFileExists()
        {
            lock (Gate)
            {
                if (!File.Exists(FilePath)) WriteDefaults();
            }
        }

        private static void WriteDefaults()
        {
            Directory.CreateDirectory(AppInfo.DataDir);
            File.WriteAllText(FilePath, DefaultFileText, new UTF8Encoding(true));
        }

        internal static AppConfig Parse(IEnumerable<string> lines)
        {
            var config = new AppConfig();
            string section = "";
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim().ToLowerInvariant();
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string value = StripComment(line.Substring(eq + 1)).Trim();
                try
                {
                    config.Apply(section, key, value);
                }
                catch (Exception ex) when (ex is FormatException || ex is OverflowException)
                {
                    Log.Error($"config.ini: invalid value for [{section}] {key} = {value}");
                }
            }
            return config;
        }

        private void Apply(string section, string key, string value)
        {
            switch (section + "." + key)
            {
                case "device.namefilter": NameFilter = value; break;
                case "device.vendorid": VendorId = ParseInt(value); break;
                case "device.productid": ProductId = ParseInt(value); break;

                case "compx.enabled": CompxEnabled = ParseBool(value); break;
                case "compx.timeoutms": CompxTimeoutMs = Clamp(ParseInt(value), 50, 10000); break;
                case "compx.multiplier": CompxMultiplier = Clamp(ParseInt(value), 1, 100); break;

                case "vendor.enabled": VendorEnabled = ParseBool(value); break;
                case "vendor.usagepage": VendorUsagePage = ParseInt(value); break;
                case "vendor.requesttype": VendorRequestType = value; break;
                case "vendor.requestbytes": VendorRequestBytes = ParseBytes(value); break;
                case "vendor.delayms": VendorDelayMs = Clamp(ParseInt(value), 0, 5000); break;
                case "vendor.readtype": VendorReadType = value; break;
                case "vendor.readreportid": VendorReadReportId = ParseInt(value); break;
                case "vendor.readlength": VendorReadLength = Clamp(ParseInt(value), 0, 4096); break;
                case "vendor.batterybyteindex": VendorBatteryByteIndex = ParseInt(value); break;
                case "vendor.rawmax": VendorRawMax = Math.Max(1, ParseInt(value)); break;

                case "display.staleminutes": StaleMinutes = Clamp(ParseInt(value), 0, 7 * 24 * 60); break;
            }
        }

        private static string StripComment(string value)
        {
            int i = value.IndexOf(" ;", StringComparison.Ordinal);
            return i >= 0 ? value.Substring(0, i) : value;
        }

        internal static int ParseInt(string value)
        {
            value = value.Trim();
            if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return int.Parse(value.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        private static bool ParseBool(string value)
        {
            switch (value.Trim().ToLowerInvariant())
            {
                case "1": case "true": case "yes": case "on": return true;
                case "0": case "false": case "no": case "off": return false;
                default: throw new FormatException();
            }
        }

        internal static byte[] ParseBytes(string value)
        {
            var bytes = new List<byte>();
            foreach (string part in value.Split(new[] { ' ', ',', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string p = part.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? part.Substring(2) : part;
                bytes.Add(byte.Parse(p, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            }
            return bytes.ToArray();
        }

        private static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));

        internal const string DefaultFileText =
@"; KLIM Battery Tray - advanced configuration
; Changes are picked up automatically at the next battery reading.
; Delete this file to restore the defaults.

[Device]
; Regular expression matched against the HID product / manufacturer name
; (also used for the Bluetooth fallback).
NameFilter = KLIM|Blaze
; USB receiver VID/PID (see Diagnostic). 0 = ignore and use NameFilter instead.
; 0x260D / 0x1026 = ""Compx 2.4G Wireless Receiver"" shipped with the KLIM Blaze Pro.
VendorId = 0x260D
ProductId = 0x1026

[Compx]
; Compx protocol: request 08 04 .. 49 on collection FF02:0002, answer in input report 09 on FF01:0000.
Enabled = true
; How long to wait for the mouse to answer, in milliseconds.
TimeoutMs = 700
; The Blaze Pro reports tens (7 = 70 %). Use 1 for a mouse that already reports percent.
Multiplier = 10

[Vendor]
; Generic request/response protocol for other receivers (disabled by default).
Enabled = false
; Usage page of the HID collection to open (0 = any).
UsagePage = 0xFF00
; Request sent before reading: None, Feature or Output.
RequestType = None
; Request bytes, first byte = report ID. Example: 05 01 00
RequestBytes =
; Delay between request and read, in milliseconds.
DelayMs = 30
; Report read back: Feature or Input.
ReadType = Feature
ReadReportId = 0x00
; 0 = automatic length.
ReadLength = 0
; Position of the battery byte in the answer (0 = report ID).
BatteryByteIndex = 1
; Raw value meaning 100 %.
RawMax = 100

[Display]
; Keep showing the last known level for this many minutes when the mouse does not answer (sleep).
StaleMinutes = 180
";
    }
}
