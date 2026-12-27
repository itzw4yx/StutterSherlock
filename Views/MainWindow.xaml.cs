using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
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

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(Dispatcher);
        DataContext = _viewModel;

        ConfigureChart();
        _viewModel.SamplesChanged += samples =>
        {
            _samples = samples;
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
        SetBar(CommitScale, last?.CommitPercent);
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
        plot.XLabel("Süre (sn)");
        plot.YLabel("Kullanım %");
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

        double right = Math.Max(WindowSeconds,
            _samples.Count > 0 ? _samples[^1].Elapsed.TotalSeconds : 0);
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

    private void UseDarkTitleBar()
    {
        int enabled = 1;
        IntPtr handle = new WindowInteropHelper(this).Handle;
        // 20 = koyu başlık çubuğu; desteklenmezse yok sayılır
        _ = NativeMethods.DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
    }
}
