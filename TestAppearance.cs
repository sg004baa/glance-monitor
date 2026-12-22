using System;
using System.IO;
using GlanceMonitor;

static class TestAppearance {
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static void Main() {
        Check(new Appearance(0,118,104).BackgroundAlpha(false) == 255, "opaque background");
        Check(new Appearance(100,118,104).BackgroundAlpha(false) == 0, "fully transparent background");
        Check(new Appearance(100,118,104).BackgroundAlpha(true) == 1, "nearly invisible hit target when click-through is disabled");
        Check(new Appearance(50,118,104).BackgroundAlpha(false) == 128, "50% transparency rounds normally");
        var malformed = Appearance.Parse(new[] { "bad", "999", "123" });
        Check(malformed.Transparency == Appearance.DefaultTransparency && malformed.Width == Appearance.MaxWidth && malformed.Height == 123,
            "invalid settings fall back and clamp independently");
        var bounded = new Appearance(-100, -100, -100);
        Check(bounded.Transparency == 0 && bounded.Width == Appearance.MinWidth && bounded.Height == Appearance.MinHeight, "lower bounds");
        var migrated = Appearance.Parse(new[] { "66", "150" });
        Check(migrated.Transparency == 66 && migrated.Width == 177 && migrated.Height == 156, "v0.2 zoom migration");
        var dir = Path.Combine(Path.GetTempPath(), "glance-appearance-test-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "appearance.txt");
        try {
            var missing = Appearance.Load(path);
            Check(missing.Transparency == 7 && missing.Width == 118 && missing.Height == 104, "initial defaults");
            new Appearance(66,230,120).Save(path);
            var first = Appearance.Load(path);
            Check(first.Transparency == 66 && first.Width == 230 && first.Height == 120, "first write persists both fields");
            new Appearance(100,100,250).Save(path);
            var second = Appearance.Load(path);
            Check(second.Transparency == 100 && second.Width == 100 && second.Height == 250 && !File.Exists(path + ".tmp"), "overwrite persists atomically");
        } finally {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }
}
