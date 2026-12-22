using System;
using System.Collections.Generic;
using GlanceMonitor;

static class TestReadouts {
    static KeyValuePair<string,double> R(string s, double v) { return new KeyValuePair<string,double>(s,v); }
    static void Check(double? actual, double? expected, string name) {
        if (actual.HasValue != expected.HasValue || (actual.HasValue && Math.Abs(actual.Value-expected.Value) > .00001)) {
            throw new Exception(name + ": got " + actual + ", expected " + expected);
        }
        Console.WriteLine("PASS " + name);
    }
    static void Main() {
        Check(Readouts.Cpu(160,200,130,100,100,80),60,"CPU deltas avoid counting idle");
        Check(Readouts.Cpu(100,100,80,100,100,80),null,"CPU no fresh sample");
        Check(Readouts.Cpu(10,20,30,100,100,80),null,"CPU counter reset");
        Check(Readouts.Memory(1000,350),65,"physical memory usage");
        Check(Readouts.Memory(1000,1150),null,"invalid memory sample");
        Check(Readouts.Disk(new[]{R("_Total", 0),R("0 C:",75),R("1 D: E:",18)}),82,"busiest physical disk, ignore aggregate");
        Check(Readouts.Disk(new[]{R("_Total", 0)}),null,"no physical disk data");
        Check(Readouts.Disk(new[]{R("0 C:",double.NaN), R("1", 130)}),0,"disk ignores invalid sample and clips percent");
        Check(Readouts.Gpu(new[]{
            R("pid_11_luid_0x0_0x1_phys_0_eng_0_engtype_3D",25),
            R("pid_12_luid_0x0_0x1_phys_0_eng_0_engtype_3D",31),
            R("pid_13_luid_0x0_0x1_phys_0_eng_1_engtype_Copy",34),
            R("pid_15_luid_0x0_0x2_phys_0_eng_0_engtype_3D",42),
        }),56,"sum per engine, not across engines or GPUs");
        Check(Readouts.Gpu(new[]{
            R("pid_11_luid_0x0_0x1_phys_0_eng_0_engtype_3D",65),
            R("pid_12_luid_0x0_0x1_phys_0_eng_0_engtype_3D",70),
        }),100,"GPU display clips aggregate to 100 percent");
        Check(Readouts.Gpu(new[]{R("unexpected",90)}),null,"unknown GPU data is not zero");
    }
}
