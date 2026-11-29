using System.Runtime.InteropServices;

namespace GameDoctor.Core.Performance;

/// <summary>
/// Grafikspeicher je Prozess aus den Windows-Leistungsindikatoren („GPU Process Memory“), wie im Task-Manager.
/// „Dediziert“ liegt auf der Grafikkarte, „Geteilt“ im Arbeitsspeicher – wächst „Geteilt“, während die Karte voll ist,
/// lagert das Spiel Grafikdaten aus. Die Werte überlappen teilweise (gemeinsam genutzte Bildpuffer), sie sind ein Anhaltspunkt.
/// </summary>
public sealed class GpuProcessMemory : IDisposable
{
    private IntPtr _query, _dedicated, _shared;
    private bool _ok;

    public GpuProcessMemory()
    {
        try
        {
            _ok = PdhOpenQuery(null, IntPtr.Zero, out _query) == 0
                  && PdhAddEnglishCounter(_query, @"\GPU Process Memory(*)\Dedicated Usage", IntPtr.Zero, out _dedicated) == 0
                  && PdhAddEnglishCounter(_query, @"\GPU Process Memory(*)\Shared Usage", IntPtr.Zero, out _shared) == 0;
        }
        catch { _ok = false; }
    }

    /// <summary>Je Prozess-ID: (dediziert, geteilt) in MB. Leer, wenn die Indikatoren nicht verfügbar sind.</summary>
    public Dictionary<int, (double DedicatedMb, double SharedMb)> Read()
    {
        var result = new Dictionary<int, (double, double)>();
        if (!_ok) return result;
        try
        {
            if (PdhCollectQueryData(_query) != 0) return result;
            foreach (var (pid, bytes) in ReadArray(_dedicated))
                result[pid] = (result.GetValueOrDefault(pid).Item1 + bytes / 1048576.0, result.GetValueOrDefault(pid).Item2);
            foreach (var (pid, bytes) in ReadArray(_shared))
                result[pid] = (result.GetValueOrDefault(pid).Item1, result.GetValueOrDefault(pid).Item2 + bytes / 1048576.0);
        }
        catch { /* Indikatoren kurzzeitig nicht lesbar */ }
        return result;
    }

    private static IEnumerable<(int Pid, long Bytes)> ReadArray(IntPtr counter)
    {
        uint size = 0, count = 0;
        if (PdhGetFormattedCounterArray(counter, PdhFmtLarge, ref size, ref count, IntPtr.Zero) != PdhMoreData || size == 0)
            yield break;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetFormattedCounterArray(counter, PdhFmtLarge, ref size, ref count, buffer) != 0) yield break;
            int itemSize = Marshal.SizeOf<PdhFmtCounterValueItem>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<PdhFmtCounterValueItem>(buffer + i * itemSize);
                var name = Marshal.PtrToStringUni(item.Name) ?? "";
                // Instanzname: pid_1234_luid_0x..._phys_0
                if (item.Status != 0 || !name.StartsWith("pid_", StringComparison.Ordinal)) continue;
                int end = name.IndexOf('_', 4);
                if (end > 4 && int.TryParse(name.AsSpan(4, end - 4), out var pid))
                    yield return (pid, item.LargeValue);
            }
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) PdhCloseQuery(_query);
        _query = IntPtr.Zero;
        _ok = false;
    }

    private const uint PdhFmtLarge = 0x00000400;
    private const uint PdhMoreData = 0x800007D2;

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhFmtCounterValueItem
    {
        public IntPtr Name;
        public uint Status;
        private uint _padding;
        public long LargeValue;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint bufferSize, ref uint itemCount, IntPtr items);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
