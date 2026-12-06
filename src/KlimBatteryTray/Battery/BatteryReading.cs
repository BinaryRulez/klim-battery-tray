using KlimBatteryTray.Config;

namespace KlimBatteryTray.Battery
{
    /// <summary>A successful battery measurement.</summary>
    internal sealed class BatteryReading
    {
        public int Percent { get; set; }
        public int Raw { get; set; }
        public bool Charging { get; set; }
        public int Millivolts { get; set; }

        /// <summary>Short technical name of the method that produced the reading (e.g. "Compx").</summary>
        public string Source { get; set; } = "";
    }

    /// <summary>One way of reading the battery level.</summary>
    internal interface IBatteryReader
    {
        string Name { get; }

        /// <summary>Returns a reading, or null with an explanation in <paramref name="detail"/>.</summary>
        BatteryReading TryRead(AppConfig config, out string detail);
    }
}
