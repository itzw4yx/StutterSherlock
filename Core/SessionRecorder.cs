using System.Diagnostics;
using StutterSherlock.Models;

namespace StutterSherlock.Core;

public sealed record RecorderSnapshot(IReadOnlyList<SystemSample> Samples, IReadOnlyList<StutterEvent> Events);

/// <summary>Probe ile örnekleyiciyi aynı saatte yürütür, olaylara bağlam ekler.</summary>
public sealed class SessionRecorder : IDisposable
{
    private readonly ContextSampler _sampler = new();
    private readonly LatencyProbe _probe = new();
    private readonly List<StutterEvent> _events = new();
    private readonly object _sync = new();

    public SessionRecorder()
    {
        _sampler.LatencySource = _probe.TakeMaxDelay;
        _sampler.SampleTaken += OnSample;
        _sampler.Enrich = Enrich;
    }

    /// <summary>Arka plan thread'inden tetiklenir.</summary>
    public event Action<SystemSample, RecorderSnapshot>? Updated;

    public int ThresholdMs
    {
        get => _probe.ThresholdMs;
        set => _probe.ThresholdMs = value;
    }

    private FpsMonitor? _fps;
    private PingMonitor? _ping;
    private Stopwatch _clock = new();
    public bool CheckNetwork { get; set; } = true;

    private SystemSample Enrich(SystemSample s)
    {
        string? game = GameDetector.Detect(s.ForegroundPid)
            ?? (s.GpuByPid?.GetValueOrDefault(s.ForegroundPid) > 40 ? GameDetector.Name(s.ForegroundPid) : null);
        double? fps = null, frame = _fps?.Read(game is null ? 0 : s.ForegroundPid, out fps);
        double? ping = _ping?.Poll();
        s = s with { Game = game, Fps = fps, PingMs = ping };

        if (frame > ThresholdMs) Add(EventKind.Frame, frame.Value, s);
        else if (_fps?.Dropped == true && fps > 0) Add(EventKind.FpsDrop, 1000 / fps.Value, s);
        if (_ping?.TakeSpike() is double spike) Add(EventKind.Network, spike, s);
        return s;
    }

    private void Add(EventKind kind, double ms, SystemSample s)
    {
        var e = new StutterEvent(DateTime.Now, _clock.Elapsed, ms, s) { Kind = kind };
        lock (_sync) _events.Add(e with { Causes = CauseAnalyzer.Analyze(s, kind) });
    }

    public void Start()
    {
        lock (_sync) _events.Clear();
        var clock = _clock = Stopwatch.StartNew();
        _fps = Environment.IsPrivilegedProcess ? FpsMonitor.TryStart() : null;
        _ping = CheckNetwork ? new PingMonitor() : null;
        _probe.Start(clock);
        _sampler.Start(clock);
    }

    public async Task<RecorderSnapshot> StopAsync()
    {
        await Task.Run(_probe.Stop);
        await _sampler.StopAsync();
        _fps?.Dispose();
        _fps = null;
        Drain();
        return Snapshot();
    }

    private void OnSample(SystemSample sample)
    {
        Drain();
        Updated?.Invoke(sample, Snapshot());
    }

    private void Drain()
    {
        IReadOnlyList<SystemSample> samples = _sampler.Snapshot();
        lock (_sync)
        {
            while (_probe.TryDequeue(out StutterEvent? stutter))
            {
                // Olayı kapsayan aralığın örneği: olaydan sonraki ilk ölçüm
                SystemSample? context = samples.FirstOrDefault(s => s.Elapsed >= stutter!.Elapsed) ?? samples.LastOrDefault();
                _events.Add(stutter! with { Context = context, Causes = CauseAnalyzer.Analyze(context, EventKind.System) });
            }
        }
    }

    private RecorderSnapshot Snapshot()
    {
        lock (_sync) return new RecorderSnapshot(_sampler.Snapshot(), _events.ToArray());
    }

    public void Dispose()
    {
        _probe.Dispose();
        _fps?.Dispose();
        _sampler.Dispose();
    }
}
