using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using StutterSherlock.Core;
using StutterSherlock.Models;

namespace StutterSherlock.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly SessionRecorder _recorder = new();
    private readonly Dispatcher _dispatcher;
    private bool _isRecording;
    private bool _isBusy;

    public MainViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _recorder.Updated += OnUpdated;
        ToggleCommand = new Command(ToggleAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<RecorderSnapshot>? SnapshotChanged;
    public ObservableCollection<StutterEvent> Stutters { get; } = new();
    public string SummaryText { get; private set; } = "";
    public string DetailText { get; private set; } = L.T("Detay için listeden veya grafikten bir takılma seç.","Select a stutter in the list or chart.");
    private StutterEvent? _selected;
    private TimeSpan _duration;

    public StutterEvent? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(_selected, value)) return;
            _selected = value;
            DetailText = value is null ? L.T("Detay için listeden veya grafikten bir takılma seç.","Select a stutter in the list or chart.") : Describe(value);
            Notify(string.Empty);
        }
    }

    private static string Describe(StutterEvent e)
    {
        var text = new System.Text.StringBuilder($"{e.Time:HH:mm:ss}  ·  {e.DurationMs:F0} ms\n\n");
        foreach (Cause c in e.Causes) text.AppendLine($"• {c.Message}  (güven %{c.Confidence})");
        if (e.Context is not { } s) return text.ToString();
        static string V(double? v, string unit) => v is double d ? $"{d:N0}{unit}" : L.T("kullanılamıyor","unavailable");
        text.AppendLine($"\nCPU: {V(s.CpuPercent, " %")}   RAM: {V(s.RamPercent, " %")}   Commit: {V(s.CommitPercent, " %")}");
        text.AppendLine($"Boş: {V(s.FreeListMb, " MB")}   Standby: {V(s.StandbyMb, " MB")}   Modified: {V(s.ModifiedMb, " MB")}");
        text.AppendLine($"GPU: {V(s.GpuPercent, " %")}   FPS: {V(s.Fps, "")}   {s.Game}");
        text.AppendLine($"Disk: {V(s.DiskActivePercent, " %")}   Kuyruk: {V(s.DiskQueue, "")}");
        text.AppendLine("\nEn çok işlemci kullananlar:");
        foreach (ProcessUsage p in s.TopProcesses) text.AppendLine($"   {p.Name}   %{p.CpuPercent:F1}");
        return text.ToString();
    }

    public bool CheckNetwork { get => _recorder.CheckNetwork; set => _recorder.CheckNetwork = value; }

    public void ShowDetail(string text)
    {
        _selected = null;
        DetailText = text;
        Notify(string.Empty);
    }

    public void RefreshLanguage()
    {
        StatusText = L.T("Hazır.","Ready.");
        ShowDetail(L.T("Detay için listeden veya grafikten bir takılma seç.","Select a stutter in the list or chart."));
    }

    public string StutterText { get; private set; } = L.T("Takılma: 0","Stutters: 0");

    public bool Is30 { get => _recorder.ThresholdMs == 30; set => SetThreshold(value, 30); }
    public bool Is50 { get => _recorder.ThresholdMs == 50; set => SetThreshold(value, 50); }
    public bool Is100 { get => _recorder.ThresholdMs == 100; set => SetThreshold(value, 100); }

    private void SetThreshold(bool selected, int milliseconds)
    {
        if (selected) _recorder.ThresholdMs = milliseconds;
    }

    public ICommand ToggleCommand { get; }
    public bool IsRecording => _isRecording;
    public string ButtonText => _isRecording ? L.T("■ Durdur","■ Stop") : L.T("● Kaydı Başlat","● Start");
    public string ElapsedText { get; private set; } = "00:00:00";
    public string CpuText { get; private set; } = "-";
    public string RamText { get; private set; } = "-";
    public string CommitText { get; private set; } = "-";
    public string StatusText { get; private set; } = L.T("Temel mod. Hazır.","Ready.");

    private async Task ToggleAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            if (_isRecording)
            {
                _isRecording = false;
                RecorderSnapshot final = await _recorder.StopAsync();
                Publish(final);
                SummaryText = CauseAnalyzer.Summarize(_duration, final.Events);
                Storage.SaveSession(SummaryText, final.Events);
                StatusText = L.T("Kaydedildi. ","Saved. ") + StutterText;
            }
            else
            {
                ElapsedText = "00:00:00";
                _duration = TimeSpan.Zero;
                Selected = null;
                Stutters.Clear();
                SummaryText = "";
                CpuText = RamText = CommitText = "-";
                Publish(new RecorderSnapshot(Array.Empty<SystemSample>(), Array.Empty<StutterEvent>()));
                _isRecording = true;
                _recorder.Start();
                StatusText = L.T("Kayıt sürüyor. Pencereyi küçültebilirsin.","Recording. You can minimize.");
            }
        }
        catch (Exception ex)
        {
            _isRecording = false;
            StatusText = $"Ölçüm hatası: {ex.Message}";
        }
        finally
        {
            _isBusy = false;
            Notify(string.Empty);
        }
    }

    private void OnUpdated(SystemSample sample, RecorderSnapshot snapshot) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (!_isRecording) return;

            _duration = sample.Elapsed;
            ElapsedText = sample.Elapsed.ToString(@"hh\:mm\:ss");
            CpuText = Format(sample.CpuPercent);
            RamText = sample.FreeRamMb is double free
                ? $"{Format(sample.RamPercent)}  ·  boş {free:N0} MB"
                : L.T("kullanılamıyor","unavailable");
            CommitText = Format(sample.CommitPercent);
            Publish(snapshot);
        });

    private void Publish(RecorderSnapshot snapshot)
    {
        StutterText = snapshot.Events.Count == 0
            ? L.T("Takılma: 0","Stutters: 0")
            : $"{L.T("Takılma","Stutters")}: {snapshot.Events.Count}  ·  max {snapshot.Events.Max(e => e.DurationMs):F0} ms";
        for (int i = Stutters.Count; i < snapshot.Events.Count; i++)
        {
            Stutters.Add(snapshot.Events[i]);
            Storage.Log($"{snapshot.Events[i].Kind}: {snapshot.Events[i].ListText}");
        }
        if (snapshot.Samples.LastOrDefault() is { } last && _isRecording)
            StatusText = last.Game is null ? L.T("Kayıt sürüyor. Tam ekran oyun bekleniyor.","Recording. Waiting for a fullscreen game.")
                : $"{L.T("Oyun","Game")}: {last.Game}  ·  FPS: {last.Fps?.ToString("F0") ?? L.T("yönetici gerekir / ölçülemedi","needs admin / not measured")}  ·  Ping: {last.PingMs?.ToString("F0") ?? "-"} ms";
        Notify(string.Empty);
        SnapshotChanged?.Invoke(snapshot);
    }

    private static string Format(double? percent) =>
        percent is double value ? $"%{value:F0}" : L.T("kullanılamıyor","unavailable");

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _recorder.Updated -= OnUpdated;
        _recorder.Dispose();
    }

    private sealed class Command(Func<Task> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public async void Execute(object? parameter) => await execute();
    }
}
