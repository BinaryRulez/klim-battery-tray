using System;
using System.Collections.Generic;
using KlimBatteryTray.Config;

namespace KlimBatteryTray.Battery
{
    /// <summary>Tries each reader in order and returns the first successful reading.</summary>
    internal sealed class BatteryService
    {
        private readonly IBatteryReader[] readers =
        {
            new CompxReader(),        // KLIM Blaze Pro receiver
            new VendorReader(),       // custom protocol from config.ini (off by default)
            new StandardHidReader(),  // receivers exposing a standard HID battery usage
            new BluetoothReader(),    // Bluetooth devices, as reported by Windows
        };

        /// <summary>Why each reader failed during the last call (for the log and the Diagnostic).</summary>
        public List<string> LastFailures { get; } = new List<string>();

        public BatteryReading Read()
        {
            var config = AppConfig.Current;
            LastFailures.Clear();
            foreach (var reader in readers)
            {
                try
                {
                    var reading = reader.TryRead(config, out string detail);
                    if (reading != null) return reading;
                    LastFailures.Add($"{reader.Name}: {detail}");
                }
                catch (Exception ex)
                {
                    LastFailures.Add($"{reader.Name}: {ex.GetType().Name}: {ex.Message}");
                    Log.Error($"{reader.Name} reader failed", ex);
                }
            }
            return null;
        }
    }
}
