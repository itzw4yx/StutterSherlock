using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using StutterSherlock.Models;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

/// <summary>~1 ms uyuyan yüksek öncelikli thread; geç uyanmayı takılma sayar.</summary>
public sealed class LatencyProbe : IDisposable
{
    private const double ExpectedMs = 1;

    private readonly ConcurrentQueue<StutterEvent> _events = new();
    private readonly object _maxSync = new();
    private Thread? _thread;
    private volatile bool _running;
    private volatile int _thresholdMs = 50;
    private double _maxDelayMs;

    public int ThresholdMs
    {
        get => _thresholdMs;
        set => _thresholdMs = value;
    }

    public void Start(Stopwatch clock)
    {
        if (_thread is not null) return;
        _events.Clear();
        TakeMaxDelay();
        _running = true;
        _thread = new Thread(() => Run(clock))
        {
            IsBackground = true,
            Priority = ThreadPriority.Highest,
            Name = "LatencyProbe"
        };
        _thread.Start();
    }

    public void Stop()
    {
        _running = false;
        _thread?.Join();
        _thread = null;
    }

    public bool TryDequeue(out StutterEvent? stutter) => _events.TryDequeue(out stutter);

    /// <summary>Son çağrıdan beri görülen en büyük gecikme.</summary>
    public double TakeMaxDelay()
    {
        lock (_maxSync)
        {
            double max = _maxDelayMs;
            _maxDelayMs = 0;
            return max;
        }
    }

    private void Run(Stopwatch clock)
    {
        bool periodSet = NativeMethods.TimeBeginPeriod(1) == 0;
        SetTimerThrottling(ignoreAllowed: false);
        try
        {
            while (_running)
            {
                long before = Stopwatch.GetTimestamp();
                NativeMethods.QueryUnbiasedInterruptTime(out ulong awakeBefore);
                Thread.Sleep(1);
                double delay = Stopwatch.GetElapsedTime(before).TotalMilliseconds - ExpectedMs;
                NativeMethods.QueryUnbiasedInterruptTime(out ulong awakeAfter);
                // Uyku süresi "unbiased" saate girmez: fark büyükse takılma değil, uykudur
                if (delay - (awakeAfter - awakeBefore) / 10_000.0 > 1000) continue;

                lock (_maxSync)
                {
                    if (delay > _maxDelayMs) _maxDelayMs = delay;
                }
                if (delay > _thresholdMs)
                    _events.Enqueue(new StutterEvent(DateTime.Now, clock.Elapsed, delay));
            }
        }
        finally
        {
            SetTimerThrottling(ignoreAllowed: true);
            if (periodSet) _ = NativeMethods.TimeEndPeriod(1);
        }
    }

    // Windows 11, küçültülmüş uygulamanın 1 ms zamanlayıcısını yok sayabilir; bunu engeller
    private static void SetTimerThrottling(bool ignoreAllowed)
    {
        var state = new NativeMethods.PowerThrottlingState
        {
            Version = 1,
            ControlMask = ignoreAllowed ? 0u : 0x4u,
            StateMask = 0
        };
        // Eski Windows sürümlerinde başarısız olur, sorun değil
        _ = NativeMethods.SetProcessInformation(Process.GetCurrentProcess().Handle, 4,
            ref state, (uint)Marshal.SizeOf<NativeMethods.PowerThrottlingState>());
    }

    public void Dispose() => Stop();
}
