using StutterSherlock.Models;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

/// <summary>Disk ve bellek listeleri için tek PDH sorgusu (yönetici gerektirmez).</summary>
public sealed class PerfCounters : IDisposable
{
    private IntPtr _query;
    private readonly IntPtr _idle, _queue, _free, _modified, _standbyCore, _standbyNormal, _standbyReserve;

    public PerfCounters()
    {
        if (NativeMethods.PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
        {
            _query = IntPtr.Zero;
            return;
        }
        _idle = Add(@"\PhysicalDisk(_Total)\% Idle Time");
        _queue = Add(@"\PhysicalDisk(_Total)\Current Disk Queue Length");
        _free = Add(@"\Memory\Free & Zero Page List Bytes");
        _modified = Add(@"\Memory\Modified Page List Bytes");
        _standbyCore = Add(@"\Memory\Standby Cache Core Bytes");
        _standbyNormal = Add(@"\Memory\Standby Cache Normal Priority Bytes");
        _standbyReserve = Add(@"\Memory\Standby Cache Reserve Bytes");
        _ = NativeMethods.PdhCollectQueryData(_query);
    }

    // İngilizce sayaç adları Türkçe Windows'ta da çalışır
    private IntPtr Add(string path) =>
        NativeMethods.PdhAddEnglishCounter(_query, path, IntPtr.Zero, out IntPtr counter) == 0 ? counter : IntPtr.Zero;

    private double? Read(IntPtr counter)
    {
        if (counter == IntPtr.Zero) return null;
        const uint DoubleNoCap = 0x200 | 0x8000;
        return NativeMethods.PdhGetFormattedCounterValue(counter, DoubleNoCap, IntPtr.Zero, out var v) == 0 && v.Status <= 1
            ? v.Value : null;
    }

    public SystemSample Fill(SystemSample sample)
    {
        if (_query == IntPtr.Zero || NativeMethods.PdhCollectQueryData(_query) != 0) return sample;
        const double Mb = 1024 * 1024;
        double? idle = Read(_idle);
        return sample with
        {
            DiskActivePercent = idle is double i ? Math.Clamp(100 - i, 0, 100) : null,
            DiskQueue = Read(_queue),
            FreeListMb = Read(_free) / Mb,
            ModifiedMb = Read(_modified) / Mb,
            StandbyMb = (Read(_standbyCore) + Read(_standbyNormal) + Read(_standbyReserve)) / Mb
        };
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero) _ = NativeMethods.PdhCloseQuery(_query);
        _query = IntPtr.Zero;
    }
}
