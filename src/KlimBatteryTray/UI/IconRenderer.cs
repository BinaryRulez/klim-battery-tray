using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using KlimBatteryTray.Hid;

namespace KlimBatteryTray.UI
{
    /// <summary>Draws the tray icon (text on a colored square) and caches the GDI icons.</summary>
    internal sealed class IconRenderer : IDisposable
    {
        private readonly Dictionary<string, Icon> cache = new Dictionary<string, Icon>();
        private readonly int size = Math.Max(16, SystemInformation.SmallIconSize.Width);

        public Icon Get(string text, Color background, Color foreground)
        {
            string key = $"{text}|{background.ToArgb()}|{foreground.ToArgb()}";
            if (cache.TryGetValue(key, out Icon icon)) return icon;
            icon = Draw(text, background, foreground);
            cache[key] = icon;
            return icon;
        }

        /// <summary>Frees every cached icon whose text differs (the displayed one is kept).</summary>
        public void Trim(string keepText)
        {
            foreach (string key in cache.Keys.Where(k => !k.StartsWith(keepText + "|", StringComparison.Ordinal)).ToList())
            {
                Destroy(cache[key]);
                cache.Remove(key);
            }
        }

        private Icon Draw(string text, Color background, Color foreground)
        {
            using (var bitmap = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bitmap))
                using (var format = new StringFormat(StringFormat.GenericTypographic))
                using (var brush = new SolidBrush(foreground))
                {
                    g.Clear(background);
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    format.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;

                    // Largest bold font whose text still fits the icon width ("100" gets a smaller font than "70").
                    float em = size * 0.92f;
                    Font font;
                    while (true)
                    {
                        font = new Font("Arial", em, FontStyle.Bold, GraphicsUnit.Pixel);
                        if (g.MeasureString(text, font, PointF.Empty, format).Width <= size + 0.5f || em <= 5f) break;
                        font.Dispose();
                        em -= 0.5f;
                    }
                    using (font)
                        g.DrawString(text, font, brush, new RectangleF(0, 0.5f, size, size), format);
                }
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }

        private static void Destroy(Icon icon)
        {
            NativeMethods.DestroyIcon(icon.Handle);
            icon.Dispose();
        }

        public void Dispose()
        {
            foreach (var icon in cache.Values) Destroy(icon);
            cache.Clear();
        }
    }
}
