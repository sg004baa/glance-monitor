using System;
using System.Collections.Generic;

namespace GlanceMonitor {
    internal static class Readouts {
        internal static double? Cpu(ulong idle, ulong kernel, ulong user, ulong oldIdle, ulong oldKernel, ulong oldUser) {
            if (idle < oldIdle || kernel < oldKernel || user < oldUser) return null;
            double total = (double)(kernel - oldKernel) + (user - oldUser);
            return total > 0 ? Percent(100 * (1 - (idle - oldIdle) / total)) : null;
        }
        internal static double? Memory(ulong total, ulong available) {
            return total == 0 || available > total ? null : Percent(100 * (1 - (double)available / total));
        }
        internal static double? Disk(IEnumerable<KeyValuePair<string,double>> instances) {
            double? busiest = null;
            foreach (var pair in instances) {
                if (String.IsNullOrEmpty(pair.Key) || !Char.IsDigit(pair.Key[0])) continue; // Not _Total
                var busy = Percent(100 - pair.Value);
                if (busy.HasValue && (!busiest.HasValue || busy > busiest)) busiest = busy;
            }
            return busiest;
        }
        internal static double? Gpu(IEnumerable<KeyValuePair<string,double>> instances) {
            var engines = new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in instances) {
                if (!pair.Key.StartsWith("pid_", StringComparison.OrdinalIgnoreCase)) continue;
                int luid = pair.Key.IndexOf("_luid_", StringComparison.OrdinalIgnoreCase);
                int type = pair.Key.LastIndexOf("_engtype_", StringComparison.OrdinalIgnoreCase);
                var percent = Percent(pair.Value);
                if (luid < 0 || type <= luid || !percent.HasValue) continue;
                string key = pair.Key.Substring(luid, type - luid);
                double total;
                engines.TryGetValue(key, out total);
                engines[key] = Math.Min(100, total + percent.Value);
            }
            double? busiest = null;
            foreach (double usage in engines.Values)
                if (!busiest.HasValue || usage > busiest) busiest = usage;
            return busiest;
        }
        internal static double? Percent(double value) {
            return Double.IsNaN(value) || Double.IsInfinity(value) ? (double?)null :
                Math.Max(0, Math.Min(100, value));
        }
    }
}
