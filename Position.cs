using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GlanceMonitor {
    sealed class DisplayArea {
        internal readonly string Name, Identity;
        internal readonly Rectangle Bounds, Work;
        internal DisplayArea(string name, string identity, Rectangle bounds, Rectangle work) {
            Name = name; Identity = identity; Bounds = bounds; Work = work;
        }
    }

    // Preferred monitor and logical offsets, independent of any temporary on-screen fallback.
    sealed class PositionPreference {
        internal readonly string Name, Identity;
        internal readonly int Right, Bottom;
        internal PositionPreference(string name, string identity, int right, int bottom) {
            Name = name; Identity = identity; Right = right; Bottom = bottom;
        }
        internal static PositionPreference Default {
            get { return new PositionPreference(null, null, 14, 14); }
        }
        internal bool Matches(DisplayArea display) {
            return !String.IsNullOrEmpty(Identity)
                ? String.Equals(Identity, display.Identity, StringComparison.OrdinalIgnoreCase)
                : !String.IsNullOrEmpty(Name) && String.Equals(Name, display.Name, StringComparison.OrdinalIgnoreCase);
        }
        internal DisplayArea Target(DisplayArea[] displays) {
            return displays.FirstOrDefault(Matches) ?? displays.OrderByDescending(d => d.Bounds.Right)
                .ThenByDescending(d => d.Bounds.Left).FirstOrDefault();
        }
        internal PositionPreference BindLegacyIdentity(DisplayArea target) {
            if (target == null || !Matches(target) || !String.IsNullOrEmpty(Identity) || String.IsNullOrEmpty(target.Identity))
                return this;
            return new PositionPreference(Name, target.Identity, Right, Bottom);
        }
        internal Point Location(DisplayArea display, Size size, float dpiScale) {
            bool preferred = Matches(display);
            var area = display.Work;
            double x = area.Right - size.Width - Math.Round((preferred ? Right : 14) * (double)dpiScale);
            double y = area.Bottom - size.Height - Math.Round((preferred ? Bottom : 14) * (double)dpiScale);
            return new Point(Clamp(x, area.Left, area.Right - size.Width),
                             Clamp(y, area.Top, area.Bottom - size.Height));
        }
        static int Clamp(double value, int min, int max) {
            return (int)Math.Max(min, Math.Min(value, max));
        }
        internal bool ShouldRemember(DisplayArea target, Rectangle start, Rectangle end, bool resizing) {
            // A resize on a temporary display may save the size, but must not
            // silently adopt the fallback monitor. A deliberate move can.
            return start != end && (!resizing || String.IsNullOrEmpty(Name) || Matches(target));
        }
        internal static PositionPreference Capture(DisplayArea target, Rectangle bounds, float dpiScale) {
            return new PositionPreference(target.Name, target.Identity,
                (int)Math.Round((target.Work.Right - bounds.Right) / dpiScale),
                (int)Math.Round((target.Work.Bottom - bounds.Bottom) / dpiScale));
        }
        internal static PositionPreference Parse(string[] lines) {
            int right, bottom;
            if ((lines.Length != 3 && lines.Length != 4) || String.IsNullOrEmpty(lines[0])
                || !Int32.TryParse(lines[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out right)
                || !Int32.TryParse(lines[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out bottom))
                return Default;
            return new PositionPreference(lines[0], lines.Length == 4 ? lines[3] : null, right, bottom);
        }
        internal static PositionPreference Load(string path) {
            try { return Parse(File.ReadAllLines(path)); }
            catch (IOException) { return Default; }
            catch (UnauthorizedAccessException) { return Default; }
        }
        internal void Save(string path) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            try {
                File.WriteAllLines(temp, new[] { Name, Right.ToString(CultureInfo.InvariantCulture),
                    Bottom.ToString(CultureInfo.InvariantCulture), Identity ?? "" });
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
