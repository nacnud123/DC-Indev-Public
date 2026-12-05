using System.Diagnostics;
using System.Text;
using DCI.Rendering;

namespace DCI;

/// <summary>Console profiler (DCI_DIAG=1 or F4), timing GPU work via Finish; DCI_DISABLE or F6 skips stages.</summary>
public static class RenderDiag
{
    private static bool sEnabled = Environment.GetEnvironmentVariable("DCI_DIAG") == "1";
    public static bool IsEnabled { get => sEnabled; set { sEnabled = value; AllocProbe.IsEnabled = value; } }
    static RenderDiag()
    {
        AllocProbe.IsEnabled = sEnabled;
    }
    public static readonly HashSet<string> Disabled = new(
        (Environment.GetEnvironmentVariable("DCI_DISABLE") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    public static readonly string[] AllStages =
        { "sky", "clouds", "opaque", "lava", "water", "waterprepass", "signs", "weather", "shadows", "entities", "paintings", "particles", "highlight", "arm", "vignette", "hud", "imgui" };

    public static int DrawCalls;
    public static long Vertices;

    private sealed class Stat
    {
        public double CpuMs, GpuMs, MaxMs;
        public int Calls, Draws;
        public long Verts;
    }
    private static readonly Dictionary<string, Stat> sStats = new();
    private static readonly List<string> sOrder = new();

    private static double sWindowSeconds;
    private static int sFrames, sTicks, sMaxTicks;
    private static double sUpdateMs, sMaxFrameMs, sFrameMsSum;
    private static long sLastAlloc;
    private static int sG0, sG1, sG2;
    private static bool sHeaderPrinted;
    private static int sCycle = -1;

    public static bool Skip(string stage) => Disabled.Count > 0 && Disabled.Contains(stage);

    public static void CycleDisabled()
    {
        sCycle = (sCycle + 1) % (AllStages.Length + 1);
        Disabled.Clear();
        if (sCycle < AllStages.Length)
        {
            Disabled.Add(AllStages[sCycle]);
        }
        Log($"disabled stage now: {(Disabled.Count == 0 ? "(none)" : AllStages[sCycle])}");
    }

    public static void Toggle()
    {
        IsEnabled = !IsEnabled;
        Log($"diagnostics {(IsEnabled ? "ON" : "OFF")}");
    }

    public static void Log(string msg) => Console.WriteLine($"[DIAG {DateTime.Now:HH:mm:ss.fff}] {msg}");

    public readonly struct Scope : IDisposable
    {
        private readonly string mName;
        private readonly long mStart;
        private readonly int mDraws;
        private readonly long mVerts;
        private readonly bool mIsOn;

        public Scope(string name)
        {
            mName = name;
            mIsOn = IsEnabled;
            mStart = mIsOn ? Stopwatch.GetTimestamp() : 0;
            mDraws = DrawCalls;
            mVerts = Vertices;
        }

        public void Dispose()
        {
            if (!mIsOn) return;
            long cpuEnd = Stopwatch.GetTimestamp();
            GlContext.Gl.Finish();
            long gpuEnd = Stopwatch.GetTimestamp();
            if (!sStats.TryGetValue(mName, out var s))
            {
                s = new Stat();
                sStats[mName] = s;
                sOrder.Add(mName);
            }
            double cpu = (cpuEnd - mStart) * 1000.0 / Stopwatch.Frequency;
            double total = (gpuEnd - mStart) * 1000.0 / Stopwatch.Frequency;
            s.CpuMs += cpu; s.GpuMs += total - cpu; s.Calls++;
            s.MaxMs = Math.Max(s.MaxMs, total);
            s.Draws += DrawCalls - mDraws; s.Verts += Vertices - mVerts;
        }
    }

    public static Scope Time(string name) => new(name);

    public static void EndFrame(double dt, Func<string> extra)
    {
        if (!IsEnabled) return;
        sFrames++;
        sWindowSeconds += dt;
        sFrameMsSum += dt * 1000;
        if (dt * 1000 > sMaxFrameMs) sMaxFrameMs = dt * 1000;

        if (dt > 0.05)
        {
            Log($"HITCH frame {dt * 1000:F1} ms (ticks this frame: {sTicksThisFrame}, update {sLastUpdateMs:F1} ms) | {extra()}");
        }

        if (sWindowSeconds >= 2.0)
        {
            Report(extra);
        }
    }

    private static int sTicksThisFrame;
    private static double sLastUpdateMs;

    public static void NoteUpdate(int ticks, double updateMs)
    {
        sTicksThisFrame = ticks;
        sLastUpdateMs = updateMs;
        sTicks += ticks;
        sMaxTicks = Math.Max(sMaxTicks, ticks);
        sUpdateMs += updateMs;
    }

    private static void Report(Func<string> extra)
    {
        var gl = GlContext.Gl;
        var sb = new StringBuilder();
        if (!sHeaderPrinted)
        {
            sHeaderPrinted = true;
            sb.AppendLine($"GL: {gl.GetStringS(Silk.NET.OpenGL.StringName.Renderer)} | {gl.GetStringS(Silk.NET.OpenGL.StringName.Vendor)} | {gl.GetStringS(Silk.NET.OpenGL.StringName.Version)}");
            sb.AppendLine($"Runtime: {Environment.Version}, Debug build assembly: {IsDebugBuild()}, 64bit: {Environment.Is64BitProcess}, cores: {Environment.ProcessorCount}");
        }

        double fps = sFrames / sWindowSeconds;
        long alloc = GC.GetTotalAllocatedBytes();
        double allocMbS = (alloc - sLastAlloc) / 1048576.0 / sWindowSeconds;
        sLastAlloc = alloc;
        int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);

        sb.AppendLine($"---- {sWindowSeconds:F1}s window: {fps:F1} FPS, avg frame {sFrameMsSum / sFrames:F2} ms, worst {sMaxFrameMs:F1} ms | ticks {sTicks / sWindowSeconds:F1}/s (max {sMaxTicks} in one frame) | update avg {sUpdateMs / sFrames:F2} ms");
        sb.AppendLine($"     GC: gen0 +{g0 - sG0}, gen1 +{g1 - sG1}, gen2 +{g2 - sG2}, alloc {allocMbS:F1} MB/s, heap {GC.GetTotalMemory(false) / 1048576} MB");
        sb.AppendLine($"     {extra()}");
        sb.AppendLine($"     allocs by source (main thread, this window): {AllocProbe.Drain()}");
        sb.AppendLine("     stage            cpu ms   gpu ms  total   worst   draws   verts(k)");
        double sumTotal = 0;
        foreach (var name in sOrder)
        {
            var s = sStats[name];
            if (s.Calls == 0) continue;
            double cpu = s.CpuMs / sFrames, gpu = s.GpuMs / sFrames;
            sumTotal += cpu + gpu;
            sb.AppendLine($"     {name,-16} {cpu,7:F2} {gpu,8:F2} {cpu + gpu,7:F2} {s.MaxMs,7:F2} {s.Draws / (double)sFrames,7:F0} {s.Verts / 1000.0 / sFrames,9:F1}");
            s.CpuMs = s.GpuMs = s.MaxMs = 0; s.Calls = 0; s.Draws = 0; s.Verts = 0;
        }
        sb.AppendLine($"     (sum of stages {sumTotal:F2} ms/frame; disabled: {(Disabled.Count == 0 ? "none" : string.Join(",", Disabled))})");
        Console.Write(sb.ToString());

        sG0 = g0; sG1 = g1; sG2 = g2;
        sWindowSeconds = 0; sFrames = 0; sTicks = 0; sMaxTicks = 0; sUpdateMs = 0; sMaxFrameMs = 0; sFrameMsSum = 0;
    }

    private static bool IsDebugBuild() =>
        typeof(RenderDiag).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false) is [DebuggableAttribute { IsJITOptimizerDisabled: true }, ..];
}
