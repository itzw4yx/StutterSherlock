namespace StutterSherlock.Models;

public sealed record ProcessUsage(string Name, int Pid, double CpuPercent, double IoMbPerSec);
