namespace StutterSherlock.Models;

public enum EventKind { System, Frame, FpsDrop, Network }

/// <summary>Yakalanan tek bir takılma. Context: olayı kapsayan sistem örneği.</summary>
public sealed record StutterEvent(DateTime Time, TimeSpan Elapsed, double DurationMs, SystemSample? Context = null)
{
    public EventKind Kind { get; init; }
    public IReadOnlyList<Cause> Causes { get; init; } = Array.Empty<Cause>();
    public string ListText => $"{Time:HH:mm:ss}   {DurationMs,4:F0} ms   {(Context?.Game is null ? "" : $"{Context.Fps:F0} FPS   ")}{(Causes.Count > 0 ? Causes[0].Title : "-")}";
}
