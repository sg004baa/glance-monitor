using System;
using System.Drawing;

namespace GlanceMonitor {
    [Flags]
    enum Corner { None = 0, Left = 1, Right = 2, Top = 4, Bottom = 8 }

    static class ResizeGeometry {
        internal static Corner Hit(Point p, Size window, int band) {
            if (p.X < 0 || p.Y < 0 || p.X >= window.Width || p.Y >= window.Height) return Corner.None;
            var x = p.X < band ? Corner.Left : (p.X >= window.Width - band ? Corner.Right : Corner.None);
            var y = p.Y < band ? Corner.Top : (p.Y >= window.Height - band ? Corner.Bottom : Corner.None);
            return x == Corner.None || y == Corner.None ? Corner.None : x | y;
        }

        internal static Rectangle Drag(Rectangle start, Corner corner, Point delta, Rectangle area, Size minimum, Size maximum) {
            if (corner == Corner.None) return start;
            bool left = (corner & Corner.Left) != 0, top = (corner & Corner.Top) != 0;
            int anchorX = left ? start.Right : start.Left;
            int anchorY = top ? start.Bottom : start.Top;
            int width = Limit(start.Width + (left ? -delta.X : delta.X), minimum.Width,
                Math.Min(maximum.Width, left ? anchorX - area.Left : area.Right - anchorX));
            int height = Limit(start.Height + (top ? -delta.Y : delta.Y), minimum.Height,
                Math.Min(maximum.Height, top ? anchorY - area.Top : area.Bottom - anchorY));
            return new Rectangle(left ? anchorX - width : anchorX, top ? anchorY - height : anchorY, width, height);
        }

        static int Limit(int value, int min, int max) {
            return Math.Max(1, Math.Min(max, Math.Max(min, value)));
        }
    }
}
