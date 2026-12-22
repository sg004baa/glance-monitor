using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace GlanceMonitor {
    static class LayerSurface {
        internal static bool Present(IntPtr hwnd, Size size, Action<Graphics> draw) {
            if (size.Width <= 0 || size.Height <= 0) return false;
            IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr surface = IntPtr.Zero, previous = IntPtr.Zero;
            try {
                var info = new BitmapInfo {
                    HeaderSize = (uint)Marshal.SizeOf(typeof(BitmapInfo)),
                    Width = size.Width, Height = -size.Height, Planes = 1, Bits = 32
                };
                IntPtr pixels;
                surface = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (surface == IntPtr.Zero || pixels == IntPtr.Zero) return false;
                // Write premultiplied BGRA directly into the top-down DIB, with no GDI conversion.
                using (var bitmap = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, pixels))
                using (var g = Graphics.FromImage(bitmap)) {
                    draw(g);
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                }
                previous = SelectObject(dc, surface);
                if (previous == IntPtr.Zero || previous == new IntPtr(-1)) return false;
                var from = new Point();
                var extent = new Extent { Width = size.Width, Height = size.Height };
                var blend = new Blend { ConstantAlpha = 255, AlphaFormat = 1 };
                return UpdateLayeredWindow(hwnd, IntPtr.Zero, IntPtr.Zero, ref extent, dc, ref from, 0, ref blend, 2);
            } finally {
                if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(dc, previous);
                if (surface != IntPtr.Zero) DeleteObject(surface);
                DeleteDC(dc);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo {
            public uint HeaderSize;
            public int Width, Height;
            public ushort Planes, Bits;
            public uint Compression, ImageBytes;
            public int XResolution, YResolution;
            public uint UsedColors, ImportantColors;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Extent { public int Width, Height; }

        [StructLayout(LayoutKind.Sequential)]
        struct Blend { public byte Operation, Flags, ConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", ExactSpelling = true)]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr targetDc, IntPtr destination,
            ref Extent size, IntPtr sourceDc, ref Point source, uint key, ref Blend blend, uint flags);
        [DllImport("gdi32.dll", ExactSpelling = true)] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", ExactSpelling = true)] static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info,
            uint colors, out IntPtr pixels, IntPtr mapping, uint offset);
        [DllImport("gdi32.dll", ExactSpelling = true)] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll", ExactSpelling = true)] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll", ExactSpelling = true)] static extern bool DeleteDC(IntPtr dc);
    }
}
