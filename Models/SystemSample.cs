namespace StutterSherlock.Models;

/// <summary>Tek bir ölçüm. null değer "kaynak kullanılamıyor" demektir.</summary>
public sealed record SystemSample(
    DateTime Time,
    TimeSpan Elapsed,
    double? CpuPercent,
    double? RamPercent,
    double? TotalRamMb,
    double? FreeRamMb,
    double? CommitPercent);
