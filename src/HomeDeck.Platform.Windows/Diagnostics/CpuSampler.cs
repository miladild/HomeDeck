using System.Runtime.InteropServices;

namespace HomeDeck.Platform.Windows.Diagnostics;

/// <summary>Total CPU load derived from the deltas of <c>GetSystemTimes</c>.</summary>
public sealed class CpuSampler
{
    private ulong _idle;
    private ulong _total;

    /// <summary>Load in percent since the previous call; null on the first call or on failure.</summary>
    public float? Sample()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return null;

        // Kernel time already includes idle time.
        var total = kernel + user;
        var primed = _total != 0;
        var totalDelta = total - _total;
        var idleDelta = idle - _idle;
        _idle = idle;
        _total = total;

        if (!primed || totalDelta == 0)
            return null;
        return Math.Clamp(100f * (1f - (float)idleDelta / totalDelta), 0f, 100f);
    }

    // FILETIME is two little-endian DWORDs, so it marshals as a single 64-bit value.
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);
}
