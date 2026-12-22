using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GlanceMonitor {
    internal sealed class Metrics : IDisposable {
        readonly PdhCounter gpu = new PdhCounter(@"\GPU Engine(*)\Utilization Percentage");
        readonly PdhCounter disk = new PdhCounter(@"\PhysicalDisk(*)\% Idle Time");
        bool cpuReady;
        ulong lastIdle, lastKernel, lastUser;

        public double?[] Collect() {
            double? cpu = null;
            ulong idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user)) {
                if (cpuReady) cpu = Readouts.Cpu(idle, kernel, user, lastIdle, lastKernel, lastUser);
                lastIdle = idle; lastKernel = kernel; lastUser = user; cpuReady = true;
            } else cpuReady = false;
            var mem = new MemoryStatus();
            mem.Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
            double? ram = GlobalMemoryStatusEx(ref mem) ? Readouts.Memory(mem.TotalPhysical, mem.AvailablePhysical) : null;
            return new double?[] { cpu, Readouts.Gpu(gpu.Collect()), ram, Readouts.Disk(disk.Collect()) };
        }
        public void Dispose() { gpu.Dispose(); disk.Dispose(); }
        [DllImport("kernel32.dll", ExactSpelling=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        [DllImport("kernel32.dll", ExactSpelling=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus {
            public uint Length, Load;
            public ulong TotalPhysical, AvailablePhysical, TotalPage, AvailablePage;
            public ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
        }
    }

    internal sealed class PdhCounter : IDisposable {
        const uint MoreData = 0x800007D2, FormatDouble = 0x200;
        const uint BufferLimit = 8 * 1024 * 1024;
        static readonly KeyValuePair<string,double>[] Empty = new KeyValuePair<string,double>[0];
        readonly string path;
        IntPtr query, counter, buffer;
        uint capacity;
        DateTime retryAt;
        int misses;
        public PdhCounter(string path) { this.path = path; }

        public IEnumerable<KeyValuePair<string,double>> Collect() {
            if (query == IntPtr.Zero) {
                if (DateTime.UtcNow < retryAt) return Empty;
                retryAt = DateTime.UtcNow.AddSeconds(15);
                if (PdhOpenQueryW(IntPtr.Zero, UIntPtr.Zero, out query) != 0) { query = IntPtr.Zero; return Empty; }
                if (PdhAddEnglishCounterW(query, path, UIntPtr.Zero, out counter) != 0) {
                    CloseQuery(); return Empty;
                }
            }
            if (PdhCollectQueryData(query) != 0) return Miss();
            uint bytes = capacity, items;
            uint result = PdhGetFormattedCounterArrayW(counter, FormatDouble, ref bytes, out items, buffer);
            if (result == MoreData && bytes > capacity && bytes <= BufferLimit) {
                IntPtr newBuffer = Marshal.AllocHGlobal((int)bytes);
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
                buffer = newBuffer;
                capacity = bytes;
                result = PdhGetFormattedCounterArrayW(counter, FormatDouble, ref bytes, out items, buffer);
            }
            int stride = Marshal.SizeOf(typeof(Item));
            if (result != 0 || buffer == IntPtr.Zero || items > capacity / (uint)stride) return Miss();
            misses = 0;
            var values = new List<KeyValuePair<string,double>>((int)items);
            long start = buffer.ToInt64(), end = start + capacity;
            for (int index = 0; index < items; index++) {
                var item = (Item)Marshal.PtrToStructure(IntPtr.Add(buffer, index * stride), typeof(Item));
                if ((item.Value.Status != 0 && item.Value.Status != 1) || item.Name == IntPtr.Zero) continue;
                long name = item.Name.ToInt64();
                if (name < start || name > end - 2) continue;
                int maxChars = (int)Math.Min(512L, (end - name) / 2);
                int len = 0;
                while (len < maxChars && Marshal.ReadInt16(item.Name, len * 2) != 0) len++;
                if (len == 0 || len == maxChars) continue;
                string label = Marshal.PtrToStringUni(item.Name, len);
                values.Add(new KeyValuePair<string,double>(label, item.Value.Number));
            }
            return values;
        }
        IEnumerable<KeyValuePair<string,double>> Miss() {
            if (++misses >= 15) { CloseQuery(); misses = 0; retryAt = DateTime.UtcNow.AddSeconds(3); }
            return Empty;
        }
        void CloseQuery() {
            if (query != IntPtr.Zero) PdhCloseQuery(query);
            query = counter = IntPtr.Zero;
        }
        public void Dispose() {
            CloseQuery();
            if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
            capacity = 0;
        }
        [StructLayout(LayoutKind.Explicit, Size=16)]
        struct Value {
            [FieldOffset(0)] public uint Status;
            [FieldOffset(8)] public double Number;
        }
        [StructLayout(LayoutKind.Sequential, Pack=8)]
        struct Item { public IntPtr Name; public Value Value; }
        [DllImport("pdh.dll", ExactSpelling=true)]
        static extern uint PdhOpenQueryW(IntPtr dataSource, UIntPtr userData, out IntPtr handle);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern uint PdhAddEnglishCounterW(IntPtr handle, string path, UIntPtr data, out IntPtr counter);
        [DllImport("pdh.dll", ExactSpelling=true)]
        static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", ExactSpelling=true)]
        static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bytes, out uint items, IntPtr buffer);
        [DllImport("pdh.dll", ExactSpelling=true)]
        static extern uint PdhCloseQuery(IntPtr query);
    }
}
