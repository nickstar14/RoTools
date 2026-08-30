using System.Windows.Input;
using Avalonia.Threading;
using RoTools.Services;

namespace RoTools.ViewModels;

public sealed class MainViewModel : ViewModelBase, IDisposable
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;
    private string _page = "afk";
    private bool _anyRunning;

    public MainViewModel(AppServices services)
    {
        _services = services;
        Afk = new AfkViewModel(services);
        Clicker = new ClickerViewModel(services);
        KeyPresser = new KeyPresserViewModel(services);
        Log = new LogViewModel(services);
        About = new AboutViewModel(services);

        StopAllCommand = new RelayCommand(services.EmergencyStop);
        SelectPageCommand = new RelayCommand<string>(page =>
        {
            if (!string.IsNullOrEmpty(page)) Page = page;
        });

        Tools = new[]
        {
            new ToolStatusViewModel(services.Afk, engine =>
            {
                var afk = (AfkEngine)engine;
                var remaining = afk.TimeToNextAction;
                return $"next {remaining.Minutes}:{remaining.Seconds:00}";
            }),
            new ToolStatusViewModel(services.Clicker, engine =>
                $"{((ClickerEngine)engine).ClickCount:N0} clicks"),
            new ToolStatusViewModel(services.KeyPresser, engine =>
            {
                var presser = (KeyPresserEngine)engine;
                return $"{presser.PressesThisBurst} / {presser.Count}";
            }),
        };

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(300),
        };
        _timer.Tick += (_, _) => RefreshStatus();
        _timer.Start();
        RefreshStatus();
    }

    public AfkViewModel Afk { get; }

    public ClickerViewModel Clicker { get; }

    public KeyPresserViewModel KeyPresser { get; }

    public LogViewModel Log { get; }

    public AboutViewModel About { get; }

    /// <summary>One row per tool, refreshed on the same tick as everything else.</summary>
    public IReadOnlyList<ToolStatusViewModel> Tools { get; }

    public ICommand StopAllCommand { get; }

    public ICommand SelectPageCommand { get; }

    public string Version => AppServices.Version;

    public string EmergencyKeyName => AppServices.EmergencyKey.Display;

    /// <summary>Which page the sidebar has selected.</summary>
    public string Page
    {
        get => _page;
        set
        {
            if (!Set(ref _page, value)) return;
            Raise(nameof(IsAfk));
            Raise(nameof(IsClicker));
            Raise(nameof(IsKeyPresser));
            Raise(nameof(IsLog));
            Raise(nameof(IsAbout));
        }
    }

    public bool IsAfk => _page == "afk";

    public bool IsClicker => _page == "clicker";

    public bool IsKeyPresser => _page == "keys";

    public bool IsLog => _page == "log";

    public bool IsAbout => _page == "about";

    /// <summary>True while any engine is running; drives the sidebar status pip.</summary>
    public bool AnyRunning
    {
        get => _anyRunning;
        private set
        {
            if (!Set(ref _anyRunning, value)) return;
            Raise(nameof(RunStateText));
        }
    }

    public string RunStateText => _anyRunning
        ? $"{Tools.Count(t => t.IsRunning)} running"
        : "Nothing running";

    private void RefreshStatus()
    {
        foreach (var tool in Tools) tool.Refresh();
        AnyRunning = Tools.Any(t => t.IsRunning);
        Raise(nameof(RunStateText));
    }

    public void Dispose()
    {
        _timer.Stop();
        Afk.Dispose();
        Clicker.Dispose();
        KeyPresser.Dispose();
    }
}
