using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using KlimBatteryTray.Config;
using static KlimBatteryTray.Hid.NativeMethods;

namespace KlimBatteryTray.Battery
{
    /// <summary>Battery level that Windows itself reports for Bluetooth devices (DEVPKEY_Bluetooth_Battery).</summary>
    internal sealed class BluetoothReader : IBatteryReader
    {
        private static readonly DEVPROPKEY FriendlyNameKey = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
        private static readonly DEVPROPKEY DeviceDescKey = new DEVPROPKEY("a45c254e-df1c-4efd-8020-67d146a850e0", 2);
        private static readonly DEVPROPKEY BatteryKey = new DEVPROPKEY("104ea319-6ee2-4701-bd47-8ddbf425bbe5", 2);

        public string Name => "Bluetooth";

        public BatteryReading TryRead(AppConfig config, out string detail)
        {
            detail = $"no Bluetooth battery for '{config.NameFilter}'";
            if (string.IsNullOrEmpty(config.NameFilter)) return null;

            Regex filter;
            try
            {
                filter = new Regex(config.NameFilter, RegexOptions.IgnoreCase);
            }
            catch (ArgumentException)
            {
                detail = "invalid NameFilter";
                return null;
            }

            IntPtr set = SetupDiGetClassDevsAll(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, DIGCF_ALLCLASSES | DIGCF_PRESENT);
            if (set == IntPtr.Zero || set == new IntPtr(-1)) return null;
            try
            {
                for (int i = 0; ; i++)
                {
                    var info = new SP_DEVINFO_DATA();
                    info.cbSize = Marshal.SizeOf(info);
                    if (!SetupDiEnumDeviceInfo(set, i, ref info)) break;

                    string name = ReadString(set, ref info, FriendlyNameKey) ?? ReadString(set, ref info, DeviceDescKey);
                    if (string.IsNullOrEmpty(name) || !filter.IsMatch(name)) continue;

                    var key = BatteryKey;
                    var buffer = new byte[4];
                    if (SetupDiGetDeviceProperty(set, ref info, ref key, out _, buffer, buffer.Length, out int size, 0) && size >= 1)
                    {
                        detail = $"Bluetooth ({name})";
                        return new BatteryReading
                        {
                            Raw = buffer[0],
                            Percent = Math.Min(100, (int)buffer[0]),
                            Source = Name,
                        };
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }
            return null;
        }

        private static string ReadString(IntPtr set, ref SP_DEVINFO_DATA info, DEVPROPKEY key)
        {
            var buffer = new byte[1024];
            if (!SetupDiGetDeviceProperty(set, ref info, ref key, out _, buffer, buffer.Length, out int size, 0) || size < 2)
                return null;
            return Encoding.Unicode.GetString(buffer, 0, size).TrimEnd('\0');
        }
    }
}
