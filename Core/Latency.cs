using System.IO;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace StutterSherlock.Core;

/// <summary>Kernel ETW: DPC, ISR and hard page fault times (needs admin).</summary>
public sealed class KernelLatency : IDisposable
{
    private readonly TraceEventSession _session = new("StutterSherlockKernel");
    private readonly object _sync = new();
    private readonly Dictionary<ulong, double> _dpc = new(), _isr = new();
    private readonly SortedList<ulong, (int Size, string Name)> _images = new();
    private int _faults;
    private double _worstFault;

    public KernelLatency()
    {
        _session.EnableKernelProvider(KernelTraceEventParser.Keywords.DeferedProcedureCalls |
            KernelTraceEventParser.Keywords.Interrupt | KernelTraceEventParser.Keywords.ImageLoad |
            KernelTraceEventParser.Keywords.MemoryHardFaults);
        var k = _session.Source.Kernel;
        k.ImageLoad += e => Image(e.ImageBase, e.ImageSize, e.FileName);
        k.ImageDCStart += e => Image(e.ImageBase, e.ImageSize, e.FileName);
        k.ImageDCStop += e => Image(e.ImageBase, e.ImageSize, e.FileName);
        k.PerfInfoDPC += e => Max(_dpc, e.Routine, e.ElapsedTimeMSec);
        k.PerfInfoThreadedDPC += e => Max(_dpc, e.Routine, e.ElapsedTimeMSec);
        k.PerfInfoTimerDPC += e => Max(_dpc, e.Routine, e.ElapsedTimeMSec);
        k.PerfInfoISR += e => Max(_isr, e.Routine, e.ElapsedTimeMSec);
        k.MemoryHardFault += e => { lock (_sync) { _faults++; _worstFault = Math.Max(_worstFault, e.ElapsedTimeMSec); } };
        Task.Factory.StartNew(() => _session.Source.Process(), TaskCreationOptions.LongRunning);
    }

    private void Image(ulong start, int size, string file)
    {
        lock (_sync) _images[start] = (size, Path.GetFileName(file));
    }

    private void Max(Dictionary<ulong, double> map, ulong routine, double ms)
    {
        lock (_sync) map[routine] = Math.Max(map.GetValueOrDefault(routine), ms * 1000);
    }

    private string Driver(ulong address)
    {
        foreach (var image in _images)
            if (address >= image.Key && address < image.Key + (ulong)image.Value.Size) return image.Value.Name;
        return "unknown";
    }

    private (string Driver, double Us)[] Top(Dictionary<ulong, double> map) =>
        map.OrderByDescending(x => x.Value).Take(40).Select(x => (Name: Driver(x.Key), Us: x.Value))
           .GroupBy(x => x.Name).Select(g => (g.Key, g.Max(x => x.Us))).Take(5).ToArray();

    public ((string Driver, double Us)[] Dpc, (string Driver, double Us)[] Isr, int Faults, double FaultUs) Read()
    {
        lock (_sync) return (Top(_dpc), Top(_isr), _faults, _worstFault * 1000);
    }

    public void Dispose() => _session.Dispose();
}
