using System;
using System.Drawing;
using System.Windows.Forms;

namespace GlanceMonitor {
    sealed class AppearanceDialog : Form {
        readonly TrackBar transparency;
        readonly Appearance original;
        internal Appearance SelectedAppearance { get { return new Appearance(transparency.Value, original.Width, original.Height); } }

        internal AppearanceDialog(Appearance initial, Action<Appearance> preview) {
            original = initial;
            Text = "Glance Monitor — Appearance";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(340, 128);

            transparency = AddSlider("Background transparency", 13, 0, 100, initial.Transparency, 5);
            transparency.ValueChanged += delegate { preview(SelectedAppearance); };

            var reset = new Button { Text = "Defaults", Location = new Point(12, 89), Size = new Size(86, 26) };
            reset.Click += delegate { transparency.Value = Appearance.DefaultTransparency; };
            var ok = new Button { Text = "OK", Location = new Point(155, 89), Size = new Size(82, 26), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Cancel", Location = new Point(246, 89), Size = new Size(82, 26), DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { reset, ok, cancel });
            AcceptButton = ok;
            CancelButton = cancel;
        }

        TrackBar AddSlider(string title, int top, int min, int max, int value, int step) {
            var label = new Label { Location = new Point(12, top), Size = new Size(316, 20) };
            var bar = new TrackBar {
                Location = new Point(12, top + 22), Size = new Size(316, 36),
                Minimum = min, Maximum = max, Value = value, TickStyle = TickStyle.None,
                SmallChange = 1, LargeChange = step, AccessibleName = title
            };
            Action update = delegate { label.Text = title + ": " + bar.Value + "%"; };
            bar.ValueChanged += delegate { update(); };
            update();
            Controls.AddRange(new Control[] { label, bar });
            return bar;
        }
    }
}
