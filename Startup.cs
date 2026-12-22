using System;
using System.Reflection;
using Microsoft.Win32;

[assembly: AssemblyTitle("Glance Monitor")]
[assembly: AssemblyProduct("Glance Monitor")]
[assembly: AssemblyVersion("0.5.2.0")]

namespace GlanceMonitor {
    enum StartupStatus { Off, ThisCopy, OtherCopy, Conflict }

    static class Startup {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "GlanceMonitor.Widget";
        const string Suffix = "\" --glance-monitor-at-sign-in";

        internal static StartupStatus GetStatus(string executable) {
            using (var key = Registry.CurrentUser.OpenSubKey(Key, false))
                return Classify(Read(key), executable);
        }

        internal static void SetEnabled(string executable, bool enabled) {
            var command = enabled ? Format(executable) : null;
            // No Run key is created just to disable an absent registration.
            using (var key = enabled ? Registry.CurrentUser.CreateSubKey(Key) : Registry.CurrentUser.OpenSubKey(Key, true)) {
                if (key == null) {
                    if (enabled) throw new InvalidOperationException("Windows did not open the startup settings for writing.");
                    return;
                }
                var status = Classify(Read(key), executable);
                if (status == StartupStatus.Conflict)
                    throw new InvalidOperationException("A conflicting startup entry was left unchanged.");
                if (enabled && status != StartupStatus.ThisCopy)
                    key.SetValue(Name, command, RegistryValueKind.String);
                if (!enabled && status != StartupStatus.Off)
                    key.DeleteValue(Name, false);
                if (Classify(Read(key), executable) != (enabled ? StartupStatus.ThisCopy : StartupStatus.Off))
                    throw new InvalidOperationException("Windows did not confirm the requested startup setting.");
            }
        }

        static object Read(RegistryKey key) {
            return key == null ? null : key.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        internal static string Format(string executable) {
            if (!ValidPath(executable))
                throw new InvalidOperationException("Startup needs a local absolute EXE path. Extract the ZIP to a regular folder first.");
            string command = "\"" + executable + Suffix;
            if (command.Length > 260)
                throw new InvalidOperationException("The EXE path is too long for Windows startup. Move it to a shorter folder path.");
            return command;
        }

        static bool ValidPath(string path) {
            return !String.IsNullOrEmpty(path) && path.Length >= 7 &&
                (path[0] >= 'A' && path[0] <= 'Z' || path[0] >= 'a' && path[0] <= 'z') &&
                path[1] == ':' && path[2] == '\\' && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                path.IndexOfAny(new[] { '"', '\r', '\n', '\0' }) < 0;
        }

        internal static StartupStatus Classify(object entry, string executable) {
            if (entry == null) return StartupStatus.Off;
            var value = entry as string;
            if (value == null || value.Length <= Suffix.Length + 1 || !value.StartsWith("\"", StringComparison.Ordinal) ||
                !value.EndsWith(Suffix, StringComparison.Ordinal)) return StartupStatus.Conflict;
            var target = value.Substring(1, value.Length - 1 - Suffix.Length);
            if (!ValidPath(target)) return StartupStatus.Conflict;
            return String.Equals(target, executable, StringComparison.OrdinalIgnoreCase)
                ? StartupStatus.ThisCopy : StartupStatus.OtherCopy;
        }
    }
}
