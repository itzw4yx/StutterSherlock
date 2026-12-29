using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using StutterSherlock.Core;

namespace StutterSherlock.Views;

/// <summary>LatencyMon benzeri gecikme ekranı. Ölçüm yalnızca pencere açıkken çalışır.</summary>
public sealed class LatencyWindow : Window
{
    private readonly LatencyProbe _probe = new() { ThresholdMs = 50 };
    private readonly KernelMonitor? _kernel = Environment.IsPrivilegedProcess ? KernelMonitor.TryStart() : null;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly TextBlock _verdict = Text("", 14);
    private readonly (TextBlock Value, ProgressBar Bar)[] _rows = new (TextBlock, ProgressBar)[5];
    private readonly Button _fix, _undo;
    private double _highest;
    private int _stutters;

    public LatencyWindow()
    {
        Title = L.T("Gecikmeler", "Latency");
        Width = 640;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.FindResource("BackgroundBrush");

        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(_verdict);
        string[] names =
        {
            L.T("Şu anki zamanlayıcı gecikmesi (yaklaşık)", "Current timer latency (approx.)"),
            L.T("En yüksek zamanlayıcı gecikmesi", "Highest timer latency"),
            L.T("En yüksek DPC süresi (sürücü)", "Highest DPC time (driver)"),
            L.T("En yüksek ISR süresi (sürücü)", "Highest ISR time (driver)"),
            L.T("Diskten sayfa okuma (hard page fault)", "Hard page faults")
        };
        for (int i = 0; i < names.Length; i++)
        {
            var value = Text("-", 13);
            var bar = new ProgressBar { Height = 8, Maximum = 2000, BorderThickness = new Thickness(0), Background = Brushes.DimGray };
            panel.Children.Add(Text(names[i], 12, 12));
            panel.Children.Add(value);
            panel.Children.Add(bar);
            _rows[i] = (value, bar);
        }

        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
        _fix = Make(L.T("Sorunu çöz", "Fix the problem"), async () => await FixAsync());
        _undo = Make(L.T("Değişiklikleri geri al", "Undo changes"), () =>
            MessageBox.Show(this, Fixer.Undo() ? L.T("Eski ayarlar geri yüklendi.", "Old settings restored.") : L.T("Bazı ayarlar geri alınamadı.", "Some settings could not be restored.")));
        buttons.Children.Add(_fix);
        buttons.Children.Add(_undo);
        if (_kernel is null)
            panel.Children.Add(Text(L.T("Sürücü ölçümü için ana ekrandan FPS ölç (yönetici) düğmesine bas.", "For driver timing, press Measure FPS (admin) on the main screen."), 12, 12));
        panel.Children.Add(buttons);
        Content = panel;

        _probe.Start(_clock);
        _timer.Tick += (_, _) => Update();
        _timer.Start();
        Closed += (_, _) => { _timer.Stop(); _probe.Dispose(); _kernel?.Dispose(); };
        Update();
    }

    private static TextBlock Text(string text, double size, double top = 0) =>
        new() { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, top, 0, 3) };

    private static Button Make(string text, Action click)
    {
        var button = new Button { Content = text, Margin = new Thickness(5) };
        button.Click += (_, _) => click();
        return button;
    }

    private void Set(int row, double us, string text)
    {
        _rows[row].Value.Text = text;
        _rows[row].Bar.Value = Math.Min(us, 2000);
        _rows[row].Bar.Foreground = us < 500 ? Brushes.LimeGreen : us < 1000 ? Brushes.Orange : Brushes.Red;
    }

    private void Update()
    {
        double now = Math.Max(0, _probe.TakeMaxDelay()) * 1000;
        _highest = Math.Max(_highest, now);
        while (_probe.TryDequeue(out _)) _stutters++;
        Set(0, now, $"{now:N0} µs");
        Set(1, _highest, $"{_highest:N0} µs");

        var k = _kernel?.Read();
        string needsAdmin = L.T("yönetici gerekir", "needs admin");
        Set(2, k?.Dpc ?? 0, k is { } a ? $"{a.Dpc:N0} µs  ·  {a.DpcDriver}" : needsAdmin);
        Set(3, k?.Isr ?? 0, k is { } b ? $"{b.Isr:N0} µs  ·  {b.IsrDriver}" : needsAdmin);
        Set(4, k?.FaultUs / 100 ?? 0, k is { } c ? $"{c.Faults}  ·  {L.T("en uzun", "longest")} {c.FaultUs / 1000:N1} ms" : needsAdmin);

        bool driver = k is { } d && Math.Max(d.Dpc, d.Isr) > 1000;
        if (driver)
        {
            string name = k!.Value.Dpc >= k.Value.Isr ? k.Value.DpcDriver : k.Value.IsrDriver;
            _verdict.Text = L.T($"Sorun sürücüde: {name}. Ses cızırtısı veya donma yapabilir. Program sürücüye dokunmaz; üreticinin sitesinden güncelle.",
                $"Driver problem: {name}. It can cause audio crackle or freezes. This app does not touch drivers; update it from the maker's site.");
        }
        else if (_stutters > 0)
            _verdict.Text = L.T($"{_stutters} donma/takılma yakalandı. Güç ayarları yardımcı olabilir.", $"{_stutters} freezes/stutters caught. Power settings may help.");
        else
            _verdict.Text = L.T("Şimdilik sorun yok. Kasma veya cızırtı olana kadar pencereyi açık tut.", "No problem so far. Keep this open until the stutter or crackle happens.")
                + (k is null ? L.T(" (Sürücüler ölçülmüyor.)", " (Drivers are not measured.)") : "");

        _fix.Visibility = driver ? Visibility.Collapsed : Visibility.Visible;
        _undo.Visibility = Fixer.CanUndo ? Visibility.Visible : Visibility.Collapsed;
    }

    private int Ask(string message, params string[] options)
    {
        int answer = -1;
        var dialog = new Window
        {
            Owner = this, Title = "Stutter Sherlock", Width = 520, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background
        };
        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            row.Children.Add(Make(options[i], () => { answer = index; dialog.Close(); }));
        }
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(Text(message, 14));
        panel.Children.Add(row);
        dialog.Content = panel;
        dialog.ShowDialog();
        return answer;
    }

    private async Task FixAsync()
    {
        List<string> fixes = Fixer.Detect();
        if (fixes.Count == 0)
        {
            Ask(L.T("Değiştirilecek bir ayar bulunamadı.", "No setting needs changing."), "OK");
            return;
        }
        string list = string.Join("\n", fixes.Select(id => "• " + Fixer.Title(id)));
        if (Ask(L.T("Çözmemi ister misin?\n\n", "Do you want me to fix it?\n\n") + list +
                L.T("\n\nBunlar yaygın nedenlerdir, sonuç garanti değil. Dizüstünde pil tüketimi artar.", "\n\nThese are common causes, not a guarantee. Laptops will use more battery."),
                L.T("Evet, isterim", "Yes, please"), L.T("Hayır, kendim yaparım", "No, I'll do it myself")) != 0) return;

        int restore = Ask(L.T("Ayarları değiştirmeden önce: geri yükleme noktası oluşturulsun mu?", "Before changing settings: create a restore point?"),
            L.T("Evet, oluştur", "Yes, create it"), L.T("Hayır, devam et", "No, continue"), L.T("İptal", "Cancel"));
        if (restore is not (0 or 1)) return;

        _fix.IsEnabled = false;
        try
        {
            if (restore == 0 && !await CreateRestorePointAsync() &&
                Ask(L.T("Geri yükleme noktası oluşturulamadı (Sistem Koruması kapalı olabilir veya son 24 saatte bir nokta var). Yine de devam?",
                        "Could not create a restore point (System Protection may be off, or one exists from the last 24 hours). Continue anyway?"),
                    L.T("Devam et", "Continue"), L.T("İptal", "Cancel")) != 0) return;
            Ask(Fixer.Apply(fixes), "OK");
        }
        catch (Exception ex)
        {
            Storage.Log("Fix error: " + ex.Message);
            Ask(ex.Message, "OK");
        }
        finally { _fix.IsEnabled = true; }
    }

    private static async Task<bool> CreateRestorePointAsync()
    {
        const string command = "try { Checkpoint-Computer -Description 'StutterSherlock' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop -WarningAction Stop; exit 0 } catch { exit 1 }";
        try
        {
            using var process = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{command}\"")
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            if (process is null) return false;
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
