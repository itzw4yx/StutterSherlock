using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

/// <summary>Ön plandaki pencere tüm ekranı kaplıyorsa oyun sayılır.</summary>
public static class GameDetector
{
    public static string? Detect(int pid)
    {
        IntPtr window = NativeMethods.GetForegroundWindow();
        var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (pid == 0 || pid == Environment.ProcessId || !NativeMethods.GetWindowRect(window, out var r)
            || !NativeMethods.GetMonitorInfo(NativeMethods.MonitorFromWindow(window, 2), ref info)) return null;
        var m = info.Monitor;
        if (r.Left > m.Left || r.Top > m.Top || r.Right < m.Right || r.Bottom < m.Bottom) return null;
        return Name(pid);
    }

    public static string? Name(int pid)
    {
        if (pid == 0 || pid == Environment.ProcessId) return null;
        try
        {
            using var p = Process.GetProcessById(pid);
            return p.ProcessName is "explorer" or "SearchHost" or "ShellExperienceHost" or "chrome" or "msedge"
                or "firefox" or "opera" or "brave" or "vlc" or "VSCodium" or "Code" or "dwm" ? null : p.ProcessName;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException) { return null; }
    }
}

public sealed class PingMonitor
{
    private Task<PingReply>? _pending;
    private long _next;
    private double? _last, _spike;

    public double? Poll()
    {
        if (_pending is { IsCompleted: true })
        {
            if (_pending.IsCompletedSuccessfully && _pending.Result.Status == IPStatus.Success)
            {
                _last = _pending.Result.RoundtripTime;
                if (_last > 150) _spike = _last;
            }
            else
            {
                _ = _pending.Exception;
                if (_last is not null) _spike = 1000; // yanıt kayboldu
                _last = null;
            }
            _pending = null;
        }
        if (_pending is null && Environment.TickCount64 >= _next)
        {
            _next = Environment.TickCount64 + 2000;
            _pending = new Ping().SendPingAsync("1.1.1.1", 1000);
        }
        return _last;
    }

    public double? TakeSpike()
    {
        double? spike = _spike;
        _spike = null;
        return spike;
    }
}
