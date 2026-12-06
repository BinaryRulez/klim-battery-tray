using System.Drawing;

namespace KlimBatteryTray.UI
{
    /// <summary>Icon colors for a battery level.</summary>
    internal sealed class BatteryStyle
    {
        public static readonly Color Green = Color.FromArgb(0, 200, 60);
        public static readonly Color Yellow = Color.FromArgb(255, 220, 0);
        public static readonly Color Orange = Color.FromArgb(255, 130, 0);
        public static readonly Color Red = Color.FromArgb(220, 0, 0);
        public static readonly Color Gray = Color.FromArgb(110, 110, 110);

        public Color Background { get; private set; }

        /// <summary>Second background color when blinking.</summary>
        public Color BlinkBackground { get; private set; }

        public Color Foreground { get; private set; }
        public bool Blink { get; private set; }

        /// <summary>
        ///  >= 70 %  black on green
        ///  >= 60 %  black on yellow
        ///  >= 50 %  black on orange
        ///  &lt; 50 %  white on blinking red / yellow
        ///  unknown  white on gray
        /// </summary>
        public static BatteryStyle For(int percent)
        {
            if (percent < 0) return new BatteryStyle { Background = Gray, Foreground = Color.White };
            if (percent >= 70) return new BatteryStyle { Background = Green, Foreground = Color.Black };
            if (percent >= 60) return new BatteryStyle { Background = Yellow, Foreground = Color.Black };
            if (percent >= 50) return new BatteryStyle { Background = Orange, Foreground = Color.Black };
            return new BatteryStyle { Background = Red, BlinkBackground = Yellow, Foreground = Color.White, Blink = true };
        }
    }
}
