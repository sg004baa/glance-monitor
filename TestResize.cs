using System;
using System.Drawing;
using GlanceMonitor;

static class TestResize {
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Main() {
        var window = new Size(120, 100);
        Check(ResizeGeometry.Hit(new Point(0,0), window,14) == (Corner.Top|Corner.Left), "top left handle");
        Check(ResizeGeometry.Hit(new Point(119,0), window,14) == (Corner.Top|Corner.Right), "top right handle");
        Check(ResizeGeometry.Hit(new Point(0,99), window,14) == (Corner.Bottom|Corner.Left), "bottom left handle");
        Check(ResizeGeometry.Hit(new Point(119,99), window,14) == (Corner.Bottom|Corner.Right), "bottom right handle");
        Check(ResizeGeometry.Hit(new Point(60,50), window,14) == Corner.None, "center moves window");
        Check(ResizeGeometry.Hit(new Point(-1,50), window,14) == Corner.None, "outside is not a handle");
        var start = new Rectangle(-500, 300, 120, 100);
        var area = new Rectangle(-800,0,800,480);
        var min = new Size(83,73);
        var max = new Size(590,520);
        var a = ResizeGeometry.Drag(start, Corner.Top|Corner.Left, new Point(-40,-11),area,min,max);
        Check(a == new Rectangle(-540,289,160,111), "independent axes; top-left keeps bottom-right fixed");
        var b = ResizeGeometry.Drag(start, Corner.Bottom|Corner.Right, new Point(15,800),area,min,max);
        Check(b == new Rectangle(-500,300,135,180), "right-bottom respects work area and keeps origin");
        var c = ResizeGeometry.Drag(start, Corner.Top|Corner.Right, new Point(-999,999),area,min,max);
        Check(c == new Rectangle(-500,327,83,73), "dragging through opposite corner clamps to minimum");
        var d = ResizeGeometry.Drag(start, Corner.Bottom|Corner.Left, new Point(-9999,-25),area,min,max);
        Check(d == new Rectangle(-800,300,420,75), "left-bottom respects negative monitor edge");
        var e = ResizeGeometry.Drag(start, Corner.Bottom|Corner.Right, new Point(9999,9999),
            new Rectangle(-3000,0,6000,5000),min,max);
        Check(e.Size == max, "maximum bounds");
    }
}
