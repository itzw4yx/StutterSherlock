namespace StutterSherlock.Models;

/// <summary>Neden kurallarının tüm eşikleri.</summary>
public static class Thresholds
{
    public const double LowFreeRamMb = 300;
    public const double LargeStandbyMb = 1024;
    public const double RamPercent = 92;
    public const double CommitPercent = 90;
    public const double DiskActivePercent = 90;
    public const double DiskQueue = 2;
    public const double CpuPercent = 95;
    public const double BackgroundCpuPercent = 30;
}
