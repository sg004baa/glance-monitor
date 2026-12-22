using System;
using GlanceMonitor;

static class TestStartup {
    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    static bool Refuses(string path) {
        try { Startup.Format(path); return false; }
        catch (InvalidOperationException) { return true; }
    }

    static void Main() {
        const string path = @"C:\Apps\Glance Monitor\計測.exe";
        const string old = @"D:\Downloads\GlanceMonitor.exe";
        var command = Startup.Format(path);
        Check(command == "\"" + path + "\" --glance-monitor-at-sign-in", "quoted executable with spaces and unicode");
        Check(Startup.Classify(null, path) == StartupStatus.Off, "absent registration is off");
        Check(Startup.Classify(command, path.ToUpperInvariant()) == StartupStatus.ThisCopy, "registered path comparison is case insensitive");
        Check(Startup.Classify(Startup.Format(old), path) == StartupStatus.OtherCopy, "older copy remains manageable");
        Check(Startup.Classify("\"" + path + "\" --unrelated", path) == StartupStatus.Conflict, "unowned command is not replaced");
        Check(Startup.Classify(123, path) == StartupStatus.Conflict, "unowned registry value type is not replaced");
        Check(Startup.Classify("\" --glance-monitor-at-sign-in", path) == StartupStatus.Conflict, "missing path is rejected");
        Check(Refuses(@"GlanceMonitor.exe") && Refuses(@"C:relative.exe"), "reject relative startup paths");
        Check(Refuses("C:\\evil\".exe"), "reject embedded quotes");
        Check(Refuses(@"\\server\share\GlanceMonitor.exe"), "reject remote UNC startup paths");
        int off = Startup.Format(@"C:\a.exe").Length - 1;
        Check(Startup.Format(@"C:\" + new string('a', 260 - off) + ".exe").Length == 260 &&
            Refuses(@"C:\" + new string('a', 261 - off) + ".exe"), "Windows startup command length limit");
    }
}
