using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using StutterSherlock.Native;

namespace StutterSherlock.Core;

/// <summary>Tek seferlik tarama. Hiçbir ayarı değiştirmez.</summary>
public static class SystemScan
{
    public static string Run()
    {
        var found = new List<string>();
        var m = new NativeMethods.MemoryStatusEx { Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref m))
        {
            double gb = m.TotalPhys / 1073741824.0;
            if (gb < 12) found.Add(L.T($"RAM {gb:F0} GB: yeni oyunlar için az olabilir.", $"{gb:F0} GB RAM may be low for new games."));
            if (m.MemoryLoad > 80) found.Add(L.T($"RAM şu an %{m.MemoryLoad} dolu. Gereksiz programları kapat.", $"RAM is {m.MemoryLoad}% full. Close unused apps."));
        }
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        if (drive.AvailableFreeSpace < drive.TotalSize * 0.1)
            found.Add(L.T("Sistem diskinde %10'dan az boş yer var. Yer aç.", "Less than 10% free on the system drive. Free some space."));
        if (Environment.TickCount64 > TimeSpan.FromDays(7).TotalMilliseconds)
            found.Add(L.T("Bilgisayar 7 günden uzun süredir açık. Yeniden başlat.", "PC has been up over 7 days. Restart it."));
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0) is 1)
            found.Add(L.T("Xbox oyun kaydı açık. Kullanmıyorsan Ayarlar > Oyun bölümünden kapat.", "Xbox game capture is on. Turn it off in Settings > Gaming if unused."));

        var heavy = new List<(string Name, long Bytes)>();
        foreach (var p in Process.GetProcesses())
            using (p) heavy.Add((p.ProcessName, p.WorkingSet64));
        found.Add(L.T("En çok RAM kullananlar: ", "Top RAM users: ") + string.Join(", ",
            heavy.GroupBy(x => x.Name).Select(g => (g.Key, Mb: g.Sum(x => x.Bytes) >> 20))
                 .OrderByDescending(x => x.Mb).Take(5).Select(x => $"{x.Key} {x.Mb} MB")));
        return L.T("Tarama sonucu:\n\n• ", "Scan result:\n\n• ") + string.Join("\n• ", found);
    }
}
