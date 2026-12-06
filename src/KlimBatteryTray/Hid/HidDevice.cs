using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Hid
{
    /// <summary>One HID top-level collection (a USB receiver exposes several of them).</summary>
    internal sealed class HidDevice
    {
        public string Path { get; private set; } = "";
        public ushort VendorId { get; private set; }
        public ushort ProductId { get; private set; }
        public string Product { get; private set; } = "";
        public string Manufacturer { get; private set; } = "";
        public bool CapsOk { get; private set; }
        public bool ReadWrite { get; private set; }
        public HIDP_CAPS Caps { get; private set; }

        public ushort UsagePage => Caps.UsagePage;
        public ushort Usage => Caps.Usage;

        /// <summary>Lists every present HID collection.</summary>
        public static List<HidDevice> Enumerate()
        {
            var list = new List<HidDevice>();
            HidD_GetHidGuid(out Guid guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return list;
            try
            {
                for (int i = 0; ; i++)
                {
                    var data = new SP_DEVICE_INTERFACE_DATA();
                    data.cbSize = Marshal.SizeOf(data);
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data)) break;

                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out int required, IntPtr.Zero);
                    if (required <= 0) continue;
                    IntPtr buffer = Marshal.AllocHGlobal(required);
                    try
                    {
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, out required, IntPtr.Zero)) continue;
                        string path = Marshal.PtrToStringUni(new IntPtr(buffer.ToInt64() + 4));
                        var device = Describe(path);
                        if (device != null) list.Add(device);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return list;
        }

        /// <summary>Opens the collection read/write when allowed, otherwise with no access (attributes only).</summary>
        public SafeFileHandle Open(out bool readWrite, bool overlapped = false)
        {
            uint flags = overlapped ? FILE_FLAG_OVERLAPPED : 0;
            var handle = CreateFile(Path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                    IntPtr.Zero, OPEN_EXISTING, flags, IntPtr.Zero);
            readWrite = !handle.IsInvalid;
            if (readWrite) return handle;
            handle.Dispose();
            return CreateFile(Path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, flags, IntPtr.Zero);
        }

        /// <summary>
        /// A device matches when its VID/PID equal the configured ones (if any are set),
        /// otherwise when its product/manufacturer name matches the regular expression.
        /// </summary>
        public bool Matches(int vendorId, int productId, string nameFilter)
        {
            if (vendorId != 0 || productId != 0)
                return (vendorId == 0 || VendorId == vendorId) && (productId == 0 || ProductId == productId);
            if (string.IsNullOrEmpty(nameFilter)) return false;
            try
            {
                return Regex.IsMatch(Product + " " + Manufacturer, nameFilter, RegexOptions.IgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static HidDevice Describe(string path)
        {
            var device = new HidDevice { Path = path };
            using (var handle = device.Open(out bool readWrite))
            {
                if (handle.IsInvalid) return null;
                device.ReadWrite = readWrite;

                var attributes = new HIDD_ATTRIBUTES();
                attributes.Size = Marshal.SizeOf(attributes);
                if (HidD_GetAttributes(handle, ref attributes))
                {
                    device.VendorId = attributes.VendorID;
                    device.ProductId = attributes.ProductID;
                }
                device.Product = ReadString(handle, product: true);
                device.Manufacturer = ReadString(handle, product: false);

                if (HidD_GetPreparsedData(handle, out IntPtr preparsed))
                {
                    try
                    {
                        if (HidP_GetCaps(preparsed, out HIDP_CAPS caps) == HIDP_STATUS_SUCCESS)
                        {
                            device.Caps = caps;
                            device.CapsOk = true;
                        }
                    }
                    finally
                    {
                        HidD_FreePreparsedData(preparsed);
                    }
                }
            }
            return device;
        }

        private static string ReadString(SafeFileHandle handle, bool product)
        {
            var buffer = new byte[512];
            bool ok = product
                ? HidD_GetProductString(handle, buffer, buffer.Length)
                : HidD_GetManufacturerString(handle, buffer, buffer.Length);
            if (!ok) return "";
            string text = Encoding.Unicode.GetString(buffer);
            int zero = text.IndexOf('\0');
            return (zero >= 0 ? text.Substring(0, zero) : text).Trim();
        }

        public override string ToString() =>
            $"VID=0x{VendorId:X4} PID=0x{ProductId:X4} \"{Product}\" ({Manufacturer}) page=0x{UsagePage:X4} usage=0x{Usage:X4}";
    }
}
