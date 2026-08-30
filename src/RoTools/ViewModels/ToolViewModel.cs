using System.Windows.Input;
using Avalonia.Threading;
using RoTools.Services;

namespace RoTools.ViewModels;

/// <summary>
/// Base for the three tool pages. The engine publishes plain fields from its
/// worker thread; this samples them five times a second on the UI thread,
/// which keeps every cross-thread concern in one place.
/// </summary>
public abstract class ToolViewModel : ViewModelBase, IDisposable
{
    private readonly DispatcherTimer _timer;
    private bool _isRunning;
    private string _status = "Idle";
    private double _progress = -1;

    protected ToolViewModel(AutomationEngine engine, AppServices services)
    {
        Engine = engine;
        Services = services;
        ToggleCommand = new RelayCommand(Toggle);

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(200),
        };
        _timer.Tick += (_, _) => Sample();
        _timer.Start();
    }

    protected AutomationEngine Engine { get; }

    protected AppServices Services { get; }

    public ICommand ToggleCommand { get; }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (!Set(ref _isRunning, value)) return;
            Raise(nameof(ToggleText));
            Raise(nameof(IsIdle));
        }
    }

    public bool IsIdle => !IsRunning;

    public string ToggleText => IsRunning ? "Stop" : "Start";

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public double Progress
    {
        get => _progress;
        private set
        {
            if (!Set(ref _progress, value)) return;
            Raise(nameof(ProgressPercent));
            Raise(nameof(HasProgress));
        }
    }

    public bool HasProgress => _progress >= 0;

    public double ProgressPercent => Math.Clamp(_progress, 0, 1) * 100;

    protected virtual void Toggle()
    {
        if (Engine.IsRunning) Engine.Stop();
        else
        {
            var permission = Services.Input.CheckPermissions();
            if (!permission.Granted && permission.Message is { } message)
            {
                Services.Log.Error(message);
                Status = message;
                return;
            }
            PushConfiguration();
            Engine.Start();
        }
        Sample();
    }

    /// <summary>Copies the view model's values onto the engine before a run.</summary>
    protected abstract void PushConfiguration();

    /// <summary>Reads live counters off the engine. Called on the UI thread.</summary>
    protected abstract void SampleCore();

    private void Sample()
    {
        IsRunning = Engine.IsRunning;
        Status = Engine.Status;
        Progress = Engine.Progress;
        SampleCore();
    }

    protected void Persist() => Services.SettingsStore.SaveDeferred();

    public virtual void Dispose() => _timer.Stop();
}
