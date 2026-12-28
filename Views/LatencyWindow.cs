using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using StutterSherlock.Native;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using StutterSherlock.Core;

namespace StutterSherlock.Views;

public sealed class LatencyWindow : Window
{
    private readonly StackPanel _view = new();
    private readonly ProcessSampler _processes = new();
    private List<string> _fixes = Fixer.Available();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly LatencyProbe _probe = new() { ThresholdMs = int.MaxValue };
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private KernelLatency? _kernel;
    private double _current, _highest;

    public LatencyWindow()
    {
        Title = "Latency";
        Width = 680; Height = 600;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)Application.Current.Resources["BackgroundBrush"];

        var fix = new Button { Content = "Fix problems", Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 8, 12, 8) };
        fix.Click += async (_, _) => { fix.IsEnabled = false; await FixAsync(); fix.IsEnabled = true; };
        var panel = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(fix, Dock.Bottom);
        panel.Children.Add(fix);
        panel.Children.Add(new ScrollViewer { Content = _view });
        Content = panel;

        try { _kernel = new KernelLatency(); }
        catch (Exception ex) { Storage.Log("Kernel: " + ex.Message); }
        _probe.Start(_clock);
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => Stop();
    }

    private void Stop()
    {
        _timer.Stop();
        _probe.Stop();
        _kernel?.Dispose();
        _kernel = null;
        _processes.Dispose();
    }

    private List<(string Kind, string Text)> _problems = new();

    private void Refresh()
    {
        _current = _probe.TakeMaxDelay() * 1000;
        _highest = Math.Max(_highest, _current);
        var (dpc, isr, faults, faultUs) = _kernel?.Read() ?? (Array.Empty<(string, double)>(), Array.Empty<(string, double)>(), 0, 0);
        var drivers = dpc.Select(d => (Type: "DPC", d.Driver, d.Us)).Concat(isr.Select(d => (Type: "ISR", d.Driver, d.Us)))
            .OrderByDescending(d => d.Us).ToArray();

        var p = new List<(string Kind, string Text)>();
        foreach (var d in drivers.Where(d => d.Us > 1000).DistinctBy(d => d.Driver))
            p.Add(("DRIVER", $"{d.Driver} is slow ({d.Us:F0} µs). Update or roll it back yourself."));
        if (faultUs > 10000) p.Add(("MANUAL", "Windows waited on the disk for memory. Close unused apps; check disk health and RAM."));
        var m = new NativeMethods.MemoryStatusEx { Length = (uint)Marshal.SizeOf<NativeMethods.MemoryStatusEx>() };
        if (NativeMethods.GlobalMemoryStatusEx(ref m) && m.MemoryLoad > 85) p.Add(("MANUAL", $"RAM is {m.MemoryLoad}% full. Close unused apps."));
        var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        if (drive.AvailableFreeSpace < drive.TotalSize / 10) p.Add(("MANUAL", "System drive has less than 10% free space."));
        var (top, _) = _processes.Sample();
        foreach (var x in top.Where(x => x.CpuPercent > 25 && x.Pid != Environment.ProcessId))
            p.Add(("MANUAL", $"{x.Name} is using {x.CpuPercent:F0}% CPU. Close it if you do not need it."));
        if (_highest > 10000) p.Add(("DELAY", $"Windows woke up late (worst {_highest / 1000:F0} ms)."));
        foreach (var fix in _fixes) p.Add(("FIXABLE", fix));
        _problems = p;

        _view.Children.Clear();
        Line($"Running {_clock.Elapsed:hh\\:mm\\:ss}", Brushes.Gray);
        Line("MEASUREMENTS", Brushes.White, 16);
        Metric("Timer delay now", _current, 2000, 10000);
        Metric("Timer delay worst", _highest, 2000, 10000);
        Metric("Pagefault worst", faultUs, 4000, 10000);
        Line($"Hard pagefaults: {faults:N0}", Brushes.Silver);
        Line($"PROBLEMS ({p.Count})", Brushes.White, 16);
        if (p.Count == 0) Line("● None measured so far.", Brushes.LightGreen);
        foreach (var (kind, text) in p)
            Line($"● [{kind}] {text}", kind == "DRIVER" ? Brushes.Tomato : kind == "FIXABLE" ? Brushes.DeepSkyBlue : Brushes.Orange);
        Line("SLOWEST DRIVERS", Brushes.White, 16);
        if (_kernel is null) Line("Driver data is not available.", Brushes.Orange);
        foreach (var d in drivers.Take(6)) Metric($"{d.Driver} ({d.Type})", d.Us, 500, 1000);
    }

    private void Line(string text, Brush color, double size = 13) =>
        _view.Children.Add(new TextBlock { Text = text, Foreground = color, FontSize = size, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, size > 13 ? 14 : 2, 0, 2) });

    private void Metric(string name, double us, double warn, double bad)
    {
        var color = us > bad ? Brushes.Tomato : us > warn ? Brushes.Orange : Brushes.LightGreen;
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var value = new TextBlock { Text = $"{us:N0} µs", Foreground = color };
        DockPanel.SetDock(value, Dock.Right);
        row.Children.Add(value);
        row.Children.Add(new TextBlock { Text = name, Foreground = Brushes.Silver });
        _view.Children.Add(row);
    }

    private async Task FixAsync()
    {
        var all = _problems.ToArray();
        if (!all.Any(x => x.Kind is "FIXABLE") || all.All(x => x.Kind == "DRIVER"))
        { Ask("Nothing here can be fixed automatically. Follow the advice in the problem list.", "OK"); return; }

        if (Ask($"{all.Length} item(s) found. Do you want us to fix it?\n\n• {string.Join("\n• ", _fixes)}\n\nDrivers and manual items are not changed.",
                "Yes, I want", "No, I'll do it myself") != 0) return;
        int restore = Ask("Warning: Windows settings will be changed.\nCreate a restore point first?", "Create and continue", "Continue without", "Cancel");
        if (restore is not (0 or 1)) return;
        if (restore == 0 && !await Task.Run(Fixer.CreateRestorePoint) &&
            Ask("The restore point could not be created.", "Continue anyway", "Cancel") != 0) return;
        try
        {
            Ask(await Task.Run(Fixer.Apply), "OK");
            _fixes = await Task.Run(Fixer.Available);
        }
        catch (Exception ex) { Ask("Fix failed: " + ex.Message, "OK"); }
    }

    private int Ask(string message, params string[] options)
    {
        int result = -1;
        var dialog = new Window { Title = "Stutter Sherlock", Owner = this, Width = 520, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Background };
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            var b = new Button { Content = options[i], Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(12, 6, 12, 6) };
            b.Click += (_, _) => { result = index; dialog.Close(); };
            buttons.Children.Add(b);
        }
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(buttons);
        dialog.Content = panel;
        dialog.ShowDialog();
        return result;
    }
}
