using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using KlimBatteryTray.Config;
using static KlimBatteryTray.Localization.Strings;

namespace KlimBatteryTray.UI
{
    /// <summary>Free-text field for the refresh interval, in seconds.</summary>
    internal sealed class IntervalDialog : Form
    {
        private readonly TextBox input;

        /// <summary>The validated value after OK.</summary>
        public int Seconds { get; private set; }

        public IntervalDialog(int currentSeconds)
        {
            Text = $"{AppInfo.DisplayName} — {T("interval.title")}";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = SystemFonts.MessageBoxFont;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(12) };

            var label = new Label
            {
                Text = T("interval.label"),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(3, 6, 3, 3),
            };
            input = new TextBox
            {
                Text = currentSeconds.ToString(CultureInfo.InvariantCulture),
                MaxLength = 6,
                Width = label.PreferredHeight * 5,
            };
            var hint = new Label
            {
                Text = T("interval.hint", Settings.MinPollSeconds, Settings.MaxPollSeconds),
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
            };

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 10, 0, 0),
            };
            var cancel = new Button { Text = T("button.cancel"), AutoSize = true, DialogResult = DialogResult.Cancel };
            var ok = new Button { Text = T("button.ok"), AutoSize = true };
            ok.Click += (s, e) => TryAccept();
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);

            layout.Controls.Add(label, 0, 0);
            layout.Controls.Add(input, 1, 0);
            layout.Controls.Add(hint, 0, 1);
            layout.SetColumnSpan(hint, 2);
            layout.Controls.Add(buttons, 0, 2);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);

            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (s, e) =>
            {
                Activate();
                input.SelectAll();
                input.Focus();
            };
        }

        private void TryAccept()
        {
            string text = input.Text.Trim();
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int value) &&
                value >= Settings.MinPollSeconds && value <= Settings.MaxPollSeconds)
            {
                Seconds = value;
                DialogResult = DialogResult.OK;
                return;
            }
            MessageBox.Show(this, T("interval.invalid", text, Settings.MinPollSeconds, Settings.MaxPollSeconds),
                            AppInfo.DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            input.SelectAll();
            input.Focus();
        }
    }
}
