namespace StutterSherlock.Models;

/// <summary>Tek bir ölçüm. null değer "kaynak kullanılamıyor" demektir.</summary>
public sealed record SystemSample(
    DateTime Time,
    TimeSpan Elapsed,
    double? CpuPercent,
    double? RamPercent,
    double? TotalRamMb,
    double? FreeRamMb,
    double? CommitPercent,
    double LatencyMs = 0)
{
    public double? StandbyMb { get; init; }
    public double? FreeListMb { get; init; }
    public double? ModifiedMb { get; init; }
    public double? DiskActivePercent { get; init; }
    public double? DiskQueue { get; init; }
    public double? GpuPercent { get; init; }
    public IReadOnlyDictionary<int, double>? GpuByPid { get; init; }
    public double? Fps { get; init; }
    public double? PingMs { get; init; }
    public string? Game { get; init; }
    public int ForegroundPid { get; init; }
    public IReadOnlyList<ProcessUsage> TopProcesses { get; init; } = Array.Empty<ProcessUsage>();
    public ProcessUsage? TopIoProcess { get; init; }
}
