using System.Diagnostics;
using System.Runtime.InteropServices;
using StutterSherlock.Models;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

public sealed class ContextSampler : IDisposable
{
    private const int Capacity = 120; // 500 ms x 120 = son 60 sn
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    private readonly Queue<SystemSample> _buffer = new(Capacity);
    private readonly object _sync = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;

    /// <summary>Arka plan thread'inden tetiklenir.</summary>
    public event Action<SystemSample>? SampleTaken;

    public Func<double>? LatencySource { get; set; }
    public Func<SystemSample, SystemSample>? Enrich { get; set; }

    public IReadOnlyList<SystemSample> Snapshot()
    {
        lock (_sync) return _buffer.ToArray();
    }

    public void Start(Stopwatch clock)
    {
        if (_cts is not null) return;
        lock (_sync) _buffer.Clear();

        _cts = new CancellationTokenSource();
        CancellationToken token = _cts.Token;
        _loop = Task.Run(() => RunAsync(clock, token));
    }

    public async Task StopAsync()
    {
        CancellationTokenSource? cts = _cts;
        if (cts is null) return;
        _cts = null;

        cts.Cancel();
        try
        {
            if (_loop is not null) await _loop.ConfigureAwait(false);
        }
        finally
        {
            cts.Dispose();
        }
    }

    private async Task RunAsync(Stopwatch clock, CancellationToken token)
    {
        bool hasPrevious = NativeMethods.GetSystemTimes(out long prevIdle, out long prevKernel, out long prevUser);
        // Kaynaklar yalnızca kayıt süresince yaşar
        using var counters = new PerfCounters();
        using var processes = new ProcessSampler();
        processes.Sample();
        using var timer = new PeriodicTimer(Interval);

        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                double? cpu = null;
                bool hasCurrent = NativeMethods.GetSystemTimes(out long idle, out long kernel, out long user);
                if (hasCurrent && hasPrevious)
                {
                    // Kernel süresi idle süresini de içerir
                    long total = (kernel - prevKernel) + (user - prevUser);
                    if (total > 0)
                        cpu = Math.Clamp(100.0 * (total - (idle - prevIdle)) / total, 0, 100);
                }
                (hasPrevious, prevIdle, prevKernel, prevUser) = (hasCurrent, idle, kernel, user);

                SystemSample sample = CreateSample(clock.Elapsed, cpu) with { LatencyMs = LatencySource?.Invoke() ?? 0 };
                sample = counters.Fill(sample);
                var (top, topIo) = processes.Sample();
                _ = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out uint foreground);
                sample = sample with { TopProcesses = top, TopIoProcess = topIo, ForegroundPid = (int)foreground };

                sample = Enrich?.Invoke(sample) ?? sample;

                lock (_sync)
                {
                    if (_buffer.Count == Capacity) _buffer.Dequeue();
                    _buffer.Enqueue(sample);
                }
                SampleTaken?.Invoke(sample);
            }
        }
        catch (OperationCanceledException)
        {
            // Kayıt durduruldu
        }
    }

    private static SystemSample CreateSample(TimeSpan elapsed, double? cpu)
    {
        var memory = new NativeMethods.MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>()
        };

        if (!NativeMethods.GlobalMemoryStatusEx(ref memory))
            return new SystemSample(DateTime.Now, elapsed, cpu, null, null, null, null);

        const double Mb = 1024 * 1024;
        double? commit = memory.TotalPageFile > 0
            ? 100.0 * (memory.TotalPageFile - memory.AvailPageFile) / memory.TotalPageFile
            : null;

        return new SystemSample(
            DateTime.Now, elapsed, cpu,
            memory.MemoryLoad,
            memory.TotalPhys / Mb,
            memory.AvailPhys / Mb,
            commit);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }
}
