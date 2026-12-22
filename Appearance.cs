using System;
using System.Globalization;
using System.IO;

namespace GlanceMonitor {
    struct Appearance {
        internal const int DefaultTransparency = 7, DefaultWidth = 118, DefaultHeight = 104;
        internal const int MinWidth = 83, MinHeight = 73, MaxWidth = 590, MaxHeight = 520;
        internal readonly int Transparency, Width, Height;

        internal Appearance(int transparency, int width, int height) {
            Transparency = Math.Min(100, Math.Max(0, transparency));
            Width = Math.Min(MaxWidth, Math.Max(MinWidth, width));
            Height = Math.Min(MaxHeight, Math.Max(MinHeight, height));
        }

        internal byte BackgroundAlpha(bool interactive) {
            // Keep blank pixels draggable when click-through is disabled, even with the background hidden.
            int alpha = (255 * (100 - Transparency) + 50) / 100;
            return (byte)Math.Max(interactive ? 1 : 0, alpha);
        }

        internal static Appearance Load(string path) {
            var fallback = new Appearance(DefaultTransparency, DefaultWidth, DefaultHeight);
            try {
                return Parse(File.ReadAllLines(path));
            } catch (IOException) { return fallback; }
              catch (UnauthorizedAccessException) { return fallback; }
        }

        internal static Appearance Parse(string[] lines) {
            int transparency = Read(lines, 0, DefaultTransparency);
            if (lines.Length == 2) {
                // v0.2 stored a single zoom percentage. Keep its displayed size.
                int percent = Math.Max(70, Math.Min(200, Read(lines, 1, 100)));
                return new Appearance(transparency, (int)Math.Round(DefaultWidth * percent / 100.0),
                    (int)Math.Round(DefaultHeight * percent / 100.0));
            }
            return new Appearance(transparency, Read(lines, 1, DefaultWidth), Read(lines, 2, DefaultHeight));
        }

        static int Read(string[] lines, int index, int fallback) {
            int parsed;
            return index < lines.Length && Int32.TryParse(lines[index], NumberStyles.Integer,
                CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        internal void Save(string path) {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            try {
                File.WriteAllLines(temp, new[] { Transparency.ToString(CultureInfo.InvariantCulture),
                    Width.ToString(CultureInfo.InvariantCulture), Height.ToString(CultureInfo.InvariantCulture) });
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
