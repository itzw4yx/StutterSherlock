using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Threading;
using StutterSherlock.Core;
using StutterSherlock.Models;

namespace StutterSherlock.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ContextSampler _sampler = new();
    private readonly Dispatcher _dispatcher;
    private bool _isRecording;
    private bool _isBusy;

    public MainViewModel(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _sampler.SampleTaken += OnSampleTaken;
        ToggleCommand = new Command(ToggleAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<IReadOnlyList<SystemSample>>? SamplesChanged;

    public ICommand ToggleCommand { get; }
    public bool IsRecording => _isRecording;
    public string ButtonText => _isRecording ? "■ Durdur" : "● Kaydı Başlat";
    public string ElapsedText { get; private set; } = "00:00:00";
    public string CpuText { get; private set; } = "-";
    public string RamText { get; private set; } = "-";
    public string CommitText { get; private set; } = "-";
    public string StatusText { get; private set; } = "Temel mod. Hazır.";

    private async Task ToggleAsync()
    {
        if (_isBusy) return;
        _isBusy = true;
        try
        {
            if (_isRecording)
            {
                _isRecording = false;
                await _sampler.StopAsync();
                StatusText = "Kayıt durduruldu.";
            }
            else
            {
                ElapsedText = "00:00:00";
                CpuText = RamText = CommitText = "-";
                SamplesChanged?.Invoke(Array.Empty<SystemSample>());
                _isRecording = true;
                _sampler.Start();
                StatusText = "Kayıt sürüyor. Pencereyi küçültebilirsin.";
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

    private void OnSampleTaken(SystemSample sample) =>
        _dispatcher.BeginInvoke(() =>
        {
            if (!_isRecording) return;

            ElapsedText = sample.Elapsed.ToString(@"hh\:mm\:ss");
            CpuText = Format(sample.CpuPercent);
            RamText = sample.FreeRamMb is double free
                ? $"{Format(sample.RamPercent)}  ·  boş {free:N0} MB"
                : "kullanılamıyor";
            CommitText = Format(sample.CommitPercent);
            Notify(string.Empty);
            SamplesChanged?.Invoke(_sampler.Snapshot());
        });

    private static string Format(double? percent) =>
        percent is double value ? $"%{value:F0}" : "kullanılamıyor";

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _sampler.SampleTaken -= OnSampleTaken;
        _sampler.Dispose();
    }

    private sealed class Command(Func<Task> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public async void Execute(object? parameter) => await execute();
    }
}
