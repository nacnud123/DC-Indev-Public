namespace DCI;

/// <summary>Allocation counts per name for the diagnostics report, on the calling thread only.</summary>
public static class AllocProbe
{
    public static bool IsEnabled;
    private static readonly Dictionary<string, long> sBytes = new();

    public readonly struct Scope : IDisposable
    {
        private readonly string mName;
        private readonly long mStart;
        public Scope(string name)
        {
            mName = name;
            mStart = IsEnabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
        }
        public void Dispose()
        {
            if (!IsEnabled) return;
            long d = GC.GetAllocatedBytesForCurrentThread() - mStart;
            sBytes[mName] = sBytes.GetValueOrDefault(mName) + d;
        }
    }

    public static Scope Measure(string name) => new(name);

    public static string Drain()
    {
        var s = string.Join(", ", sBytes.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key}={kv.Value / 1048576.0:F1}MB"));
        sBytes.Clear();
        return s;
    }
}
