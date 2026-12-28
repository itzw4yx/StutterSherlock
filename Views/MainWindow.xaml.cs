using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using StutterSherlock.Core;
using StutterSherlock.Models;
using StutterSherlock.Native;
using StutterSherlock.ViewModels;
using Color = ScottPlot.Color;

namespace StutterSherlock.Views;

public partial class MainWindow : Window
{
    private const double WindowSeconds = 60;
    private readonly MainViewModel _viewModel;
    private IReadOnlyList<SystemSample> _samples = Array.Empty<SystemSample>();
    private IReadOnlyList<StutterEvent> _events = Array.Empty<StutterEvent>();

    public MainWindow()
    {
        InitializeComponent();
        L.English = Storage.LoadEnglish();
        _viewModel = new MainViewModel(Dispatcher);
        DataContext = _viewModel;

        ConfigureChart();
        // FPS mode: start recording by itself when a fullscreen game appears
        var watch = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        watch.Tick += (_, _) =>
        {
            _ = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out uint pid);
            if (!_viewModel.IsRecording && OwnedWindows.Count == 0 && GameDetector.Detect((int)pid) is not null)
                _viewModel.ToggleCommand.Execute(null);
        };
        if (Environment.IsPrivilegedProcess) watch.Start();
        ApplyLanguage();
        Chart.PreviewMouseLeftButtonDown += OnChartClick;
        _viewModel.SnapshotChanged += snapshot =>
        {
            _samples = snapshot.Samples;
            _events = snapshot.Events;
            Redraw();
            UpdateBars();
        };
        _viewModel.PropertyChanged += (_, _) => OnViewModelChanged();
        Loaded += (_, _) => PlayIntro();
        Activated += (_, _) => UpdatePulse();
        Deactivated += (_, _) => UpdatePulse();
        StateChanged += (_, _) =>
        {
            Redraw();
            UpdatePulse();
        };
        SourceInitialized += (_, _) => UseDarkTitleBar();
        Closed += (_, _) => _viewModel.Dispose();
    }

    private bool _wasRecording;
    private string _lastStatus = "";

    private void OnViewModelChanged()
    {
        if (_viewModel.IsRecording != _wasRecording)
        {
            _wasRecording = _viewModel.IsRecording;
            UpdatePulse();
        }
        if (_viewModel.StatusText != _lastStatus)
        {
            _lastStatus = _viewModel.StatusText;
            Status.BeginAnimation(OpacityProperty, Animate(0, 1, 400));
        }
    }

    private void PlayIntro()
    {
        Root.BeginAnimation(OpacityProperty, Animate(0, 1, 450));
        RootOffset.BeginAnimation(TranslateTransform.YProperty, Animate(16, 0, 450));
    }

    // Nabız yalnızca pencere öndeyken döner: oyun sırasında kaynak harcamaz
    private void UpdatePulse()
    {
        RecordDot.BeginAnimation(OpacityProperty, null);
        RecordDot.Opacity = _viewModel.IsRecording ? 1 : 0;
        if (!_viewModel.IsRecording || !IsActive || WindowState == WindowState.Minimized) return;

        var pulse = new DoubleAnimation(1, 0.25, TimeSpan.FromMilliseconds(800))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever
        };
        Timeline.SetDesiredFrameRate(pulse, 15);
        RecordDot.BeginAnimation(OpacityProperty, pulse);
    }

    private void UpdateBars()
    {
        if (WindowState == WindowState.Minimized) return;
        SystemSample? last = _samples.Count > 0 ? _samples[^1] : null;
        SetBar(CpuScale, last?.CpuPercent);
        SetBar(RamScale, last?.RamPercent);
    }

    private static void SetBar(ScaleTransform bar, double? percent)
    {
        var animation = new DoubleAnimation((percent ?? 0) / 100, TimeSpan.FromMilliseconds(300))
        {
            EasingFunction = new CubicEase()
        };
        Timeline.SetDesiredFrameRate(animation, 30);
        bar.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
    }

    private static DoubleAnimation Animate(double from, double to, int milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds)) { EasingFunction = new CubicEase() };

    private void ConfigureChart()
    {
        var plot = Chart.Plot;
        plot.FigureBackground.Color = Color.FromHex("#222222");
        plot.DataBackground.Color = Color.FromHex("#222222");
        plot.Axes.Color(Color.FromHex("#999999"));
        plot.Grid.MajorLineColor = Color.FromHex("#333333");
        plot.Legend.BackgroundColor = Color.FromHex("#181818");
        plot.Legend.FontColor = Color.FromHex("#E6E6E6");
        plot.Legend.OutlineColor = Color.FromHex("#333333");
        plot.XLabel("s");
        plot.YLabel("%");
        plot.Axes.Right.Label.Text = "ms / FPS";
        Chart.UserInputProcessor.IsEnabled = false;
        Redraw();
    }

    private void Redraw()
    {
        // Küçültülmüşken çizim yapılmaz
        if (WindowState == WindowState.Minimized) return;

        var plot = Chart.Plot;
        plot.Clear();
        AddLine("RAM %", "#0078D7", s => s.RamPercent);
        AddLine("CPU %", "#A0A0A0", s => s.CpuPercent);
        AddLine("GPU %", "#B36BFF", s => s.GpuPercent);

        double right = Math.Max(WindowSeconds,
            _samples.Count > 0 ? _samples[^1].Elapsed.TotalSeconds : 0);
        AddLatency(right - WindowSeconds);
        plot.Axes.SetLimits(right - WindowSeconds, right, 0, 105);
        plot.ShowLegend(ScottPlot.Alignment.UpperLeft);
        Chart.Refresh();
    }

    private void AddLine(string label, string hex, Func<SystemSample, double?> selector)
    {
        var points = _samples.Where(s => selector(s).HasValue).ToArray();
        if (points.Length == 0) return;

        var line = Chart.Plot.Add.ScatterLine(
            points.Select(s => s.Elapsed.TotalSeconds).ToArray(),
            points.Select(s => selector(s)!.Value).ToArray());
        line.Color = Color.FromHex(hex);
        line.LineWidth = 2;
        line.LegendText = label;
    }

    // Sarı: gecikme (sağ eksen). Kırmızı: takılmalar
    private void AddLatency(double left)
    {
        var plot = Chart.Plot;
        var visible = _events.Where(e => e.Elapsed.TotalSeconds >= left).ToArray();
        double top = 100;

        if (_samples.Count > 0)
        {
            var line = plot.Add.ScatterLine(
                _samples.Select(s => s.Elapsed.TotalSeconds).ToArray(),
                _samples.Select(s => s.LatencyMs).ToArray());
            line.Color = Color.FromHex("#FFD23F");
            line.LineWidth = 1.5f;
            line.LegendText = "ms";
            line.Axes.YAxis = plot.Axes.Right;
            top = Math.Max(top, _samples.Max(s => s.LatencyMs) * 1.1);
        }

        var fps = _samples.Where(s => s.Fps.HasValue).ToArray();
        if (fps.Length > 0)
        {
            var line = plot.Add.ScatterLine(fps.Select(s => s.Elapsed.TotalSeconds).ToArray(), fps.Select(s => s.Fps!.Value).ToArray());
            line.Color = Color.FromHex("#3DDC84");
            line.LineWidth = 2;
            line.LegendText = "FPS";
            line.Axes.YAxis = plot.Axes.Right;
            top = Math.Max(top, fps.Max(s => s.Fps!.Value) * 1.1);
        }

        if (visible.Length > 0)
        {
            var dots = plot.Add.Markers(
                visible.Select(e => e.Elapsed.TotalSeconds).ToArray(),
                visible.Select(e => e.DurationMs).ToArray());
            dots.Color = Color.FromHex("#FF4D4D");
            dots.MarkerSize = 9;
            dots.LegendText = "Stutter";
            dots.Axes.YAxis = plot.Axes.Right;
            top = Math.Max(top, visible.Max(e => e.DurationMs) * 1.1);
        }

        plot.Axes.SetLimitsY(0, top, plot.Axes.Right);
    }

    // Tıklanan yere en yakın kırmızı noktayı seçer
    private void OnChartClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var plot = Chart.Plot;
        var area = plot.RenderManager.LastRender.DataRect;
        double scale = VisualTreeHelper.GetDpi(Chart).DpiScaleX;
        Point mouse = e.GetPosition(Chart);

        double Distance(StutterEvent s)
        {
            double dx = plot.Axes.Bottom.GetPixel(s.Elapsed.TotalSeconds, area) - mouse.X * scale;
            double dy = plot.Axes.Right.GetPixel(s.DurationMs, area) - mouse.Y * scale;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        StutterEvent? nearest = _events.MinBy(Distance);
        if (nearest is null || Distance(nearest) > 14 * scale) return;
        _viewModel.Selected = nearest;
        StutterList.ScrollIntoView(nearest);
    }

    private void ApplyLanguage()
    {
        ScanButton.Content = L.T("PC Tara", "Scan PC");
        AdminButton.Content = L.T("FPS modu (yönetici)", "FPS mode (admin)");
        AdminButton.Visibility = Environment.IsPrivilegedProcess ? Visibility.Collapsed : Visibility.Visible;
        LangButton.Content = L.English ? "Türkçe" : "English";
        AdminButton.Content = L.T("FPS modu", "FPS mode");
        AdminButton.ToolTip = L.T("Yönetici olarak yeniden açar ve oyun FPS'ini ölçer", "Restarts as admin to measure game FPS");
        Title0.Text = L.T("İşlemci", "Processor");
        Title1.Text = L.T("Bellek", "Memory");
        Title2.Text = L.T("Sonuç", "Result");
        ListTitle.Text = L.T("Takılmalar (birine tıkla)", "Stutters (click one)");
        DetailTitle.Text = L.T("Ne oldu?", "What happened?");
        SensLabel.Text = L.T("Hassasiyet:", "Sensitivity:");
        S30.Content = L.T("Yüksek", "High");
        S50.Content = "Normal";
        S100.Content = L.T("Düşük", "Low");
        Net.Content = L.T("İnternet gecikmesini de ölç", "Also check network lag");
    }

    private void OnLanguage(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsRecording) return;
        L.English = !L.English;
        Storage.SaveEnglish(L.English);
        ApplyLanguage();
        _viewModel.RefreshLanguage();
    }

    private async void OnScan(object sender, RoutedEventArgs e)
    {
        string result = await Task.Run(SystemScan.Run);
        Storage.Log(result);
        _viewModel.ShowDetail(result);
    }

    private void OnAdmin(object sender, RoutedEventArgs e)
    {
        if (Confirm(L.T("FPS modu, oyunun FPS değerini ve takılan kareleri ölçer. Hiçbir ayarı değiştirmez. Yönetici izni gerekir. Yeniden açılsın mı?",
                "FPS mode measures game FPS and late frames. It changes no settings. It needs administrator rights. Restart now?")))
            Restart();
    }

    private void OnLatency(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsRecording) { MessageBox.Show(this, "Stop the recording first."); return; }
        if (Environment.IsPrivilegedProcess) new Views.LatencyWindow { Owner = this }.ShowDialog();
        else if (Confirm("Latency measurement needs administrator rights. Restart now? Then click Latency again.")) Restart();
    }

    private bool Confirm(string text) =>
        MessageBox.Show(this, text, "Stutter Sherlock", MessageBoxButton.YesNo) == MessageBoxResult.Yes;

    private void Restart()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" });
            Close();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // Kullanıcı izin penceresini reddetti
        }
    }

    private void UseDarkTitleBar()
    {
        int enabled = 1;
        IntPtr handle = new WindowInteropHelper(this).Handle;
        // 20 = koyu başlık çubuğu; desteklenmezse yok sayılır
        _ = NativeMethods.DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
    }
}
