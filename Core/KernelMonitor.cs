using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace StutterSherlock.Core;

/// <summary>ETW ile DPC/ISR süreleri, sürücü adı ve sayfa hataları (yönetici gerekir).</summary>
public sealed class KernelMonitor : IDisposable
{
    private readonly TraceEventSession _session = new("StutterSherlockKernel");
    private readonly List<(ulong Start, ulong End, string Name)> _drivers = new();
    private readonly object _sync = new();
    private double _dpc, _isr, _fault;
    private ulong _dpcRoutine, _isrRoutine;
    private int _faults;

    private KernelMonitor()
    {
        _session.EnableKernelProvider(KernelTraceEventParser.Keywords.ImageLoad | KernelTraceEventParser.Keywords.DeferedProcedureCalls
            | KernelTraceEventParser.Keywords.Interrupt | KernelTraceEventParser.Keywords.MemoryHardFaults);
        var k = _session.Source.Kernel;
        k.ImageDCStart += d => AddImage(d.ImageBase, d.ImageSize, d.FileName);
        k.ImageLoad += d => AddImage(d.ImageBase, d.ImageSize, d.FileName);
        k.PerfInfoDPC += d => Dpc(d.ElapsedTimeMSec, d.Routine);
        k.PerfInfoThreadedDPC += d => Dpc(d.ElapsedTimeMSec, d.Routine);
        k.PerfInfoTimerDPC += d => Dpc(d.ElapsedTimeMSec, d.Routine);
        k.PerfInfoISR += d => { lock (_sync) if (d.ElapsedTimeMSec * 1000 > _isr) (_isr, _isrRoutine) = (d.ElapsedTimeMSec * 1000, d.Routine); };
        k.MemoryHardFault += d => { lock (_sync) { _faults++; _fault = Math.Max(_fault, d.ElapsedTimeMSec * 1000); } };
        Task.Factory.StartNew(() => _session.Source.Process(), TaskCreationOptions.LongRunning);
    }

    public static KernelMonitor? TryStart()
    {
        try { return new KernelMonitor(); }
        catch (Exception ex) { Storage.Log("Kernel: " + ex.Message); return null; }
    }

    private void AddImage(ulong start, int size, string file)
    {
        if (!file.EndsWith(".sys", StringComparison.OrdinalIgnoreCase) && !file.EndsWith("ntoskrnl.exe", StringComparison.OrdinalIgnoreCase)) return;
        lock (_sync) _drivers.Add((start, start + (ulong)size, file[(file.LastIndexOf('\\') + 1)..]));
    }

    private void Dpc(double ms, ulong routine)
    {
        lock (_sync) if (ms * 1000 > _dpc) (_dpc, _dpcRoutine) = (ms * 1000, routine);
    }

    private string Name(ulong address) =>
        _drivers.FirstOrDefault(d => address >= d.Start && address < d.End).Name ?? "?";

    public (double Dpc, string DpcDriver, double Isr, string IsrDriver, int Faults, double FaultUs) Read()
    {
        lock (_sync) return (_dpc, Name(_dpcRoutine), _isr, Name(_isrRoutine), _faults, _fault);
    }

    public void Dispose() => _session.Dispose();
}
