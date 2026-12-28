using StutterSherlock.Models;

namespace StutterSherlock.Core;

public static class CauseAnalyzer
{
    public static IReadOnlyList<Cause> Analyze(SystemSample? s, EventKind kind = EventKind.System)
    {
        var causes = new List<Cause>();
        if (kind == EventKind.Network)
            return new[] { new Cause(CauseKind.Network, L.T("Ağ gecikmesi","Network lag"),
                L.T("İnternet yanıtı yavaşladı. Wi-Fi yerine kablo dene, indirmeleri durdur.","The internet replied slowly. Try a cable instead of Wi-Fi and pause downloads."), 70) };
        if (s is not null)
        {
            if (s.FreeListMb < Thresholds.LowFreeRamMb && s.StandbyMb > Thresholds.LargeStandbyMb)
                causes.Add(new(CauseKind.Standby, L.T("Standby listesi","Standby list"),
                    L.T("Standby listesi doldu, boş bellek tükendi. Windows önbelleği boşaltırken takılma oluşuyor.","Free memory ran out while the standby cache is large. Freeing it causes stutter."), 75));

            if (s.RamPercent > Thresholds.RamPercent || s.CommitPercent > Thresholds.CommitPercent)
                causes.Add(new(CauseKind.Memory, L.T("Bellek yetersiz","Low memory"),
                    L.T("Bellek yetersiz, Windows diske takas yapıyor.","Not enough memory, Windows is swapping to disk. Close unused apps."), 80));

            bool busy = s.DiskActivePercent > Thresholds.DiskActivePercent;
            bool queued = s.DiskQueue > Thresholds.DiskQueue;
            if (busy || queued)
            {
                string who = s.TopIoProcess is { } io ? $" {L.T("En çok okuma/yazma","Top disk user")}: {io.Name} ({io.IoMbPerSec:F1} MB/s)." : "";
                causes.Add(new(CauseKind.Disk, L.T("Disk meşgul","Disk busy"), L.T("Disk o an çok meşguldü.","The disk was very busy.") + who, busy && queued ? 85 : 65));
            }

            if (s.CpuPercent > Thresholds.CpuPercent)
                causes.Add(new(CauseKind.Cpu, L.T("İşlemci dolu","CPU full"), L.T("İşlemci tamamen doluydu.","The CPU was completely full. Lower game settings or close apps."), 80));

            if (kind is EventKind.Frame or EventKind.FpsDrop)
            {
                if (s.GpuPercent > 95)
                    causes.Add(new(CauseKind.Game, L.T("Ekran kartı dolu","GPU at limit"), L.T("Ekran kartı tam kapasitede. Çözünürlük, gölge veya efektleri düşür.","The GPU is at its limit. Lower resolution, shadows or effects."), 85));
                else if (s.GpuPercent < 60 && s.CpuPercent > 60)
                    causes.Add(new(CauseKind.Cpu, L.T("İşlemci darboğazı","Likely CPU bottleneck"), L.T("Ekran kartı beklerken işlemci yoğundu. Görüş mesafesi ve kalabalık ayarlarını düşür.","The GPU was waiting while the CPU was busy. Lower view distance and crowd settings."), 60));
            }

            foreach (ProcessUsage p in s.TopProcesses)
            {
                if (p.Pid == s.ForegroundPid || p.CpuPercent <= Thresholds.BackgroundCpuPercent) continue;
                causes.Add(new(CauseKind.Background, p.Name,
                    $"{p.Name} {L.T("arka planda yoğun çalışıyordu, kapatmayı dene","was busy in the background, try closing it")} (CPU %{p.CpuPercent:F0}).",
                    (int)Math.Min(90, 50 + p.CpuPercent - Thresholds.BackgroundCpuPercent)));
            }
        }

        if (causes.Count == 0)
            causes.Add(kind == EventKind.System
                ? new(CauseKind.Unknown, L.T("Belirsiz","Unclear"), L.T("Kaynaklar normaldi. Sürücü veya donanım gecikmesi olabilir.","Resources were normal. Possibly a driver or hardware delay."), 30)
                : new(CauseKind.Game, L.T("Oyun karesi gecikti","Late game frame"), L.T("Oyunun karesi geç geldi. Ekran kartı sürücüsü, shader derlemesi veya grafik ayarı olabilir.","A game frame arrived late: GPU driver, shader compilation or graphics settings."), 40));

        return causes.OrderByDescending(c => c.Confidence).ToArray();
    }

    public static string Summarize(TimeSpan duration, IReadOnlyList<StutterEvent> events)
    {
        if (events.Count == 0) return L.T($"{duration.TotalMinutes:F1} dakikada takılma yok.", $"No stutter in {duration.TotalMinutes:F1} minutes.");
        string all = string.Join(", ", events.SelectMany(e => e.Causes).GroupBy(c => c.Title).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{g.Key} ×{g.Count()}"));
        Cause top = events.Select(e => e.Causes[0]).GroupBy(c => c.Kind).MaxBy(g => g.Count())!.First();
        return L.T($"{duration.TotalMinutes:F1} dakikada {events.Count} takılma, en kötü {events.Max(e => e.DurationMs):F0} ms.\nEn sık neden: {top.Message}\n{all}",
                   $"{events.Count} stutters in {duration.TotalMinutes:F1} minutes, worst {events.Max(e => e.DurationMs):F0} ms.\nMost common cause: {top.Message}\n{all}");
    }
}
