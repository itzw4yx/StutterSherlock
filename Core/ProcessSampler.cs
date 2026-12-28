using System.Diagnostics;
using System.Runtime.InteropServices;
using StutterSherlock.Models;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

/// <summary>Tüm işlemleri tek NT çağrısıyla okur; işlem başına handle açmaz (x64).</summary>
public sealed class ProcessSampler : IDisposable
{
    private const int SystemProcessInformation = 5;
    private const int LengthMismatch = unchecked((int)0xC0000004);

    private int _size = 512 * 1024;
    private IntPtr _buffer;
    private Dictionary<int, (long Created, long Cpu, long Io)> _previous = new();
    private long _previousStamp;

    public (IReadOnlyList<ProcessUsage> TopCpu, ProcessUsage? TopIo) Sample()
    {
        var none = (Array.Empty<ProcessUsage>(), (ProcessUsage?)null);
        if (_buffer == IntPtr.Zero) _buffer = Marshal.AllocHGlobal(_size);

        int status = NativeMethods.NtQuerySystemInformation(SystemProcessInformation, _buffer, _size, out int needed);
        if (status == LengthMismatch)
        {
            _size = needed + 64 * 1024;
            Marshal.FreeHGlobal(_buffer);
            _buffer = Marshal.AllocHGlobal(_size);
            status = NativeMethods.NtQuerySystemInformation(SystemProcessInformation, _buffer, _size, out _);
        }
        if (status != 0) return none;

        long stamp = Stopwatch.GetTimestamp();
        double seconds = _previousStamp == 0 ? 0 : Stopwatch.GetElapsedTime(_previousStamp, stamp).TotalSeconds;
        var current = new Dictionary<int, (long, long, long)>(_previous.Count);
        var usages = new List<(IntPtr Entry, int Pid, double Cpu, double Io)>();

        IntPtr entry = _buffer;
        while (true)
        {
            int pid = (int)Marshal.ReadInt64(entry, 80);
            long created = Marshal.ReadInt64(entry, 32);
            long cpu = Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48);
            long io = Marshal.ReadInt64(entry, 232) + Marshal.ReadInt64(entry, 240);
            if (pid != 0)
            {
                current[pid] = (created, cpu, io);
                if (seconds > 0 && _previous.TryGetValue(pid, out var old) && old.Created == created)
                    usages.Add((entry, pid,
                        Math.Max(0, (cpu - old.Cpu) / (seconds * TimeSpan.TicksPerSecond * Environment.ProcessorCount) * 100),
                        Math.Max(0, (io - old.Io) / seconds / (1024 * 1024))));
            }
            int next = Marshal.ReadInt32(entry, 0);
            if (next == 0) break;
            entry += next;
        }
        _previous = current;
        _previousStamp = stamp;
        if (usages.Count == 0) return none;

        // Ad metni yalnızca listeye girenler için oluşturulur
        ProcessUsage Build((IntPtr Entry, int Pid, double Cpu, double Io) u)
        {
            int bytes = (ushort)Marshal.ReadInt16(u.Entry, 56);
            IntPtr text = Marshal.ReadIntPtr(u.Entry, 64);
            string name = text == IntPtr.Zero ? "System" : Marshal.PtrToStringUni(text, bytes / 2);
            return new ProcessUsage(name, u.Pid, u.Cpu, u.Io);
        }

        var top = usages.OrderByDescending(u => u.Cpu).Take(5).Select(Build).ToArray();
        var topIo = usages.MaxBy(u => u.Io);
        return (top, topIo.Io > 0.1 ? Build(topIo) : null);
    }

    public void Dispose()
    {
        if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
        _buffer = IntPtr.Zero;
    }
}
