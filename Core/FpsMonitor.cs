using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Session;

namespace StutterSherlock.Core;

/// <summary>DXGI / D3D9 "Present" olaylarından kare süresi ölçer (yönetici gerekir).</summary>
public sealed class FpsMonitor : IDisposable
{
    private static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    private static readonly Guid D3D9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");

    private readonly TraceEventSession _session;
    private readonly object _sync = new();
    private volatile int _pid;
    private double _last, _worst, _sum, _average;
    private int _count;

    public bool Dropped { get; private set; }

    private FpsMonitor()
    {
        _session = new TraceEventSession("StutterSherlockFps");
        _session.Source.AllEvents += OnEvent;
        _session.EnableProvider(Dxgi);
        _session.EnableProvider(D3D9);
        Task.Factory.StartNew(() => _session.Source.Process(), TaskCreationOptions.LongRunning);
    }

    public static FpsMonitor? TryStart()
    {
        try { return new FpsMonitor(); }
        catch (Exception ex) { Storage.Log("FPS: " + ex.Message); return null; }
    }

    private void OnEvent(TraceEvent e)
    {
        if (e.ProcessID != _pid) return;
        if (!(e.ProviderGuid == Dxgi && (int)e.ID == 42 || e.ProviderGuid == D3D9 && (int)e.ID == 1)) return;
        lock (_sync)
        {
            double now = e.TimeStampRelativeMSec, frame = now - _last;
            if (_last > 0 && frame is > 0 and < 5000)
            {
                _sum += frame;
                _count++;
                _worst = Math.Max(_worst, frame);
            }
            _last = now;
        }
    }

    /// <summary>Son aralığın en kötü kare süresini döndürür.</summary>
    public double? Read(int pid, out double? fps)
    {
        lock (_sync)
        {
            if (pid != _pid) { _pid = pid; _last = _sum = _worst = _average = 0; _count = 0; }
            fps = _sum > 0 ? 1000 * _count / _sum : null;
            double? worst = _count > 0 ? _worst : null;
            // FPS düşüşü: kendi ortalamasının %60'ının altı
            Dropped = fps < _average * 0.6;
            if (fps is double f) _average = _average == 0 ? f : _average * 0.95 + f * 0.05;
            _sum = _worst = 0;
            _count = 0;
            return worst;
        }
    }

    public void Dispose() => _session.Dispose();
}
