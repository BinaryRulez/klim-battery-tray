using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Hid
{
    /// <summary>A HID value capability (one field of a report).</summary>
    internal sealed class HidValueCap
    {
        public ushort UsagePage, LinkCollection, UsageMin, UsageMax, BitSize, ReportCount;
        public byte ReportId;
        public int LogicalMin, LogicalMax;
    }

    /// <summary>Helpers to inspect report descriptors and exchange reports.</summary>
    internal static class HidReports
    {
        public static List<HidValueCap> GetValueCaps(IntPtr preparsed, short reportType, int count)
        {
            var result = new List<HidValueCap>();
            if (count <= 0) return result;
            var buffer = new byte[count * CapsSize];
            ushort n = (ushort)count;
            if (HidP_GetValueCaps(reportType, buffer, ref n, preparsed) != HIDP_STATUS_SUCCESS) return result;
            for (int i = 0; i < n; i++)
            {
                int o = i * CapsSize;
                bool isRange = buffer[o + 12] != 0;
                var cap = new HidValueCap
                {
                    UsagePage = BitConverter.ToUInt16(buffer, o),
                    ReportId = buffer[o + 2],
                    LinkCollection = BitConverter.ToUInt16(buffer, o + 6),
                    BitSize = BitConverter.ToUInt16(buffer, o + 18),
                    ReportCount = BitConverter.ToUInt16(buffer, o + 20),
                    LogicalMin = BitConverter.ToInt32(buffer, o + 40),
                    LogicalMax = BitConverter.ToInt32(buffer, o + 44),
                    UsageMin = BitConverter.ToUInt16(buffer, o + 56),
                };
                cap.UsageMax = isRange ? BitConverter.ToUInt16(buffer, o + 58) : cap.UsageMin;
                result.Add(cap);
            }
            return result;
        }

        /// <summary>Report IDs used by a report type (value and button fields); {0} when none.</summary>
        public static List<byte> GetReportIds(IntPtr preparsed, short reportType, int valueCount, int buttonCount)
        {
            var ids = new List<byte>();
            foreach (var cap in GetValueCaps(preparsed, reportType, valueCount))
                if (!ids.Contains(cap.ReportId)) ids.Add(cap.ReportId);
            if (buttonCount > 0)
            {
                var buffer = new byte[buttonCount * CapsSize];
                ushort n = (ushort)buttonCount;
                if (HidP_GetButtonCaps(reportType, buffer, ref n, preparsed) == HIDP_STATUS_SUCCESS)
                    for (int i = 0; i < n; i++)
                        if (!ids.Contains(buffer[i * CapsSize + 2])) ids.Add(buffer[i * CapsSize + 2]);
            }
            if (ids.Count == 0) ids.Add(0);
            ids.Sort();
            return ids;
        }

        /// <summary>
        /// Reads one input report from a handle opened with FILE_FLAG_OVERLAPPED.
        /// Returns null on timeout or error.
        /// </summary>
        public static byte[] ReadInput(SafeFileHandle handle, int length, int timeoutMs)
        {
            IntPtr buffer = Marshal.AllocHGlobal(length);
            IntPtr overlappedPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
            try
            {
                using (var done = new ManualResetEvent(false))
                {
                    var overlapped = new NativeOverlapped { EventHandle = done.SafeWaitHandle.DangerousGetHandle() };
                    Marshal.StructureToPtr(overlapped, overlappedPtr, false);

                    if (!ReadFile(handle, buffer, length, IntPtr.Zero, overlappedPtr))
                    {
                        if (Marshal.GetLastWin32Error() != ERROR_IO_PENDING) return null;
                        if (!done.WaitOne(timeoutMs))
                        {
                            CancelIo(handle);
                            GetOverlappedResult(handle, overlappedPtr, out _, true); // wait until the buffer is released
                            return null;
                        }
                    }
                    if (!GetOverlappedResult(handle, overlappedPtr, out int read, false) || read <= 0) return null;
                    var result = new byte[read];
                    Marshal.Copy(buffer, result, 0, read);
                    return result;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
                Marshal.FreeHGlobal(overlappedPtr);
            }
        }

        public static string Hex(byte[] bytes, int max = int.MaxValue)
        {
            if (bytes == null) return "";
            var sb = new StringBuilder();
            int n = Math.Min(bytes.Length, max);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(bytes[i].ToString("X2"));
            }
            if (bytes.Length > max) sb.Append(" …");
            return sb.ToString();
        }

        public static string UsageName(ushort page, ushort usage)
        {
            if (page == 0x01 && usage == 0x02) return "mouse";
            if (page == 0x01 && usage == 0x06) return "keyboard";
            if (page == 0x01 && usage == 0x80) return "system control";
            if (page == 0x0C) return "consumer";
            if (page == 0x84 || page == 0x85) return "power";
            if (page >= 0xFF00) return "VENDOR";
            return "other";
        }
    }
}
