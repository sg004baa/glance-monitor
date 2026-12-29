using System;
using System.Drawing;
using System.IO;
using GlanceMonitor;

static class TestPosition {
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    static DisplayArea Display(string name, string identity, int x, int y, int w, int h) {
        var area = new Rectangle(x,y,w,h);
        return new DisplayArea(name, identity, area, area);
    }
    static void Main() {
        var left = Display("DISPLAY1","left",0,0,1920,1080);
        var right = Display("DISPLAY2","right",1920,0,1920,1080);
        var size = new Size(120,100);
        var preferred = new PositionPreference("DISPLAY2","right",20,40);
        Check(preferred.Target(new[]{left,right}) == right, "preferred monitor wins");
        Check(preferred.Location(right,size,1) == new Point(3700,940), "saved offsets");
        Check(preferred.Target(new[]{left}) == left && preferred.Location(left,size,1) == new Point(1786,966),
            "missing monitor uses temporary default anchor");
        Check(preferred.Identity == "right" && preferred.Right == 20 && preferred.Bottom == 40, "fallback leaves preference intact");
        Check(preferred.Target(new[]{left,right}) == right && preferred.Location(right,size,1) == new Point(3700,940),
            "restored monitor regains exact anchor even while fallback remains visible");
        var renumbered = Display("DISPLAY3","right",1920,0,1920,1080);
        var other = Display("DISPLAY2","other",-1920,0,1920,1080);
        Check(preferred.Target(new[]{left,other,renumbered}) == renumbered, "monitor interface survives DISPLAY renumbering");
        Check(preferred.Target(new[]{left,other}) == left && !preferred.Matches(other),
            "reused DISPLAY name is not a missing physical monitor");
        Check(preferred.Target(new DisplayArea[0]) == null, "no displays does not alter preference");
        var smaller = new DisplayArea("DISPLAY3","right",new Rectangle(-1600,0,1600,900),
            new Rectangle(-1600,0,1560,860));
        Check(preferred.Location(smaller,new Size(150,125),1.25f) == new Point(-215,685),
            "work area, negative origin and DPI offsets");
        Check(new PositionPreference("DISPLAY1","left",Int32.MaxValue,Int32.MaxValue)
            .Location(left,size,2) == Point.Empty, "huge legacy offsets safely clamp");
        Check(preferred.Location(right,new Size(3000,2000),1) == right.Work.Location, "oversized widget keeps top-left visible");
        var start = new Rectangle(1786,966,120,100);
        var end = new Rectangle(1700,900,120,100);
        Check(!preferred.ShouldRemember(left,start,start,false), "stationary click never saves fallback");
        Check(!preferred.ShouldRemember(left,start,new Rectangle(1786,966,130,120),true),
            "resize on fallback saves size only");
        Check(preferred.ShouldRemember(left,start,end,false), "deliberate move can choose a new preferred monitor");
        var replacement = PositionPreference.Capture(left,end,1);
        Check(replacement.Matches(left) && replacement.Location(left,size,1) == end.Location, "explicit move persists new anchor");
        Check(preferred.ShouldRemember(right,new Rectangle(3700,940,120,100),
            new Rectangle(3690,940,130,100),true), "resize on preferred monitor can update anchor");
        var old = PositionPreference.Parse(new[]{"DISPLAY2","20","40"});
        Check(old.Matches(right) && old.Identity == null, "legacy three lines are readable");
        Check(Object.ReferenceEquals(old,old.BindLegacyIdentity(left)), "legacy preference does not bind fallback");
        var migrated = old.BindLegacyIdentity(right);
        Check(migrated.Identity == "right" && migrated.Right == old.Right && migrated.Bottom == old.Bottom, "legacy binds matching monitor without changing offsets");
        Check(PositionPreference.Parse(new[]{"DISPLAY2","bad","40"}).Name == null, "invalid position uses default");
        Check(PositionPreference.Default.Target(new[]{left,right}) == right, "fresh install still defaults to rightmost");
        var dir = Path.Combine(Path.GetTempPath(), "glance-position-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir,"position.txt");
        try {
            Check(PositionPreference.Load(path).Name == null, "missing file uses default");
            preferred.Save(path);
            var restored = PositionPreference.Load(path);
            Check(restored.Name == preferred.Name && restored.Identity == preferred.Identity &&
                restored.Right == preferred.Right && restored.Bottom == preferred.Bottom, "saved monitor identity and logical offsets round trip");
            replacement.Save(path);
            restored = PositionPreference.Load(path);
            Check(restored.Matches(left) && !File.Exists(path+".tmp"), "atomic replacement saves explicit new target");
        } finally {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path+".tmp")) File.Delete(path+".tmp");
            if (Directory.Exists(dir)) Directory.Delete(dir);
        }
    }
}
