using System;
using System.Collections.Generic;
using Unity.Profiling;

namespace AsfaltSehir
{
    /// <summary>Profiler işaretleri ("AS." önekiyle Profiler penceresinde ve AutoShot "perf" ölçümünde görünür).
    /// Track açıkken (yalnız ölçüm) her işaretin ayırdığı çöp de sayılır. Maliyeti ihmal edilir.</summary>
    public static class Perf
    {
        public sealed class Mark
        {
            public readonly string name; readonly ProfilerMarker pm; public long bytes, calls;
            public Mark(string n) { name = n; pm = new ProfilerMarker(n); All.Add(this); }
            public Scope Auto() { pm.Begin(); return new Scope(this, Track ? UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() : -1); }
            public readonly struct Scope : IDisposable
            {
                readonly Mark m; readonly long b0;
                public Scope(Mark m, long b0) { this.m = m; this.b0 = b0; }
                public void Dispose() { m.pm.End(); if (b0 >= 0) { long d = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() - b0; if (d > 0) m.bytes += d; m.calls++; } }
            }
        }
        public static bool Track;
        public static readonly List<Mark> All = new List<Mark>();
        public static readonly Mark Traffic = new Mark("AS.Traffic"), Peds = new Mark("AS.Peds"), Player = new Mark("AS.Player"),
            Chunks = new Mark("AS.Chunks"), Build = new Mark("AS.ChunkBuild"), DayNight = new Mark("AS.DayNight"), Metro = new Mark("AS.Metro"),
            Sfx = new Mark("AS.Sfx"), Hud = new Mark("AS.HudGUI"), Map = new Mark("AS.Map"), Landmarks = new Mark("AS.Landmarks"),
            Cam = new Mark("AS.Camera"), Cable = new Mark("AS.Cable");
        public static IEnumerable<string> Names { get { foreach (var m in All) yield return m.name; } }
        public static void ResetBytes() { foreach (var m in All) { m.bytes = 0; m.calls = 0; } }
    }
}
