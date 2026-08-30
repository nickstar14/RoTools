using Avalonia.Threading;
using RoTools.Services;

namespace RoTools.ViewModels;

public sealed class AfkViewModel : ToolViewModel
{
    private readonly AfkEngine _afk;
    private readonly DispatcherTimer _robloxPoll;

    private string _countdown = "Ready";
    private string _sessionSummary = "No session yet";
    private RobloxPresence _roblox = RobloxPresence.None;

    public AfkViewModel(AppServices services) : base(services.Afk, services)
    {
        _afk = services.Afk;

        _robloxPoll = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(3),
        };
        _robloxPoll.Tick += (_, _) => PollRoblox();
        _robloxPoll.Start();
        PollRoblox();
    }

    public int MinIntervalFloor => AfkEngine.MinIntervalMinutes;

    public int MaxIntervalCeiling => AfkEngine.MaxIntervalMinutes;

    public double MinMinutes
    {
        get => Services.Settings.AfkMinMinutes;
        set
        {
            var minutes = (int)Math.Round(value);
            if (Services.Settings.AfkMinMinutes == minutes) return;
            Services.Settings.AfkMinMinutes = minutes;
            if (minutes > Services.Settings.AfkMaxMinutes) MaxMinutes = minutes;
            _afk.MinMinutes = minutes;
            Raise();
            Raise(nameof(IntervalSummary));
            Persist();
        }
    }

    public double MaxMinutes
    {
        get => Services.Settings.AfkMaxMinutes;
        set
        {
            var minutes = (int)Math.Round(value);
            if (Services.Settings.AfkMaxMinutes == minutes) return;
            Services.Settings.AfkMaxMinutes = minutes;
            if (minutes < Services.Settings.AfkMinMinutes) MinMinutes = minutes;
            _afk.MaxMinutes = minutes;
            Raise();
            Raise(nameof(IntervalSummary));
            Persist();
        }
    }

    public bool FocusRoblox
    {
        get => Services.Settings.AfkFocusRoblox;
        set
        {
            if (Services.Settings.AfkFocusRoblox == value) return;
            Services.Settings.AfkFocusRoblox = value;
            _afk.FocusRoblox = value;
            Raise();
            Persist();
        }
    }

    public bool RequireRoblox
    {
        get => Services.Settings.AfkRequireRoblox;
        set
        {
            if (Services.Settings.AfkRequireRoblox == value) return;
            Services.Settings.AfkRequireRoblox = value;
            _afk.RequireRoblox = value;
            Raise();
            Persist();
        }
    }

    public string IntervalSummary =>
        $"A move every {Services.Settings.AfkMinMinutes}-{Services.Settings.AfkMaxMinutes} minutes, " +
        "chosen at random each cycle.";

    public string Countdown
    {
        get => _countdown;
        private set => Set(ref _countdown, value);
    }

    public string SessionSummary
    {
        get => _sessionSummary;
        private set => Set(ref _sessionSummary, value);
    }

    public bool RobloxDetected => _roblox.Running;

    public string RobloxStatusText => _roblox.Running ? "Roblox is running" : "Roblox not detected";

    /// <summary>What the probe actually matched on - shown as a tooltip and in the card.</summary>
    public string RobloxDetail => _roblox.Detail;

    protected override void PushConfiguration()
    {
        _afk.MinMinutes = Services.Settings.AfkMinMinutes;
        _afk.MaxMinutes = Services.Settings.AfkMaxMinutes;
        _afk.FocusRoblox = Services.Settings.AfkFocusRoblox;
        _afk.RequireRoblox = Services.Settings.AfkRequireRoblox;
    }

    protected override void SampleCore()
    {
        if (!_afk.IsRunning)
        {
            Countdown = "Ready";
            return;
        }

        var remaining = _afk.TimeToNextAction;
        Countdown = remaining.TotalHours >= 1
            ? $"{(int)remaining.TotalHours}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Minutes}:{remaining.Seconds:00}";

        if (_afk.StartedAt is { } started)
        {
            var elapsed = DateTime.Now - started;
            SessionSummary = $"{_afk.ActionCount} moves - running for " +
                             (elapsed.TotalHours >= 1
                                 ? $"{(int)elapsed.TotalHours}h {elapsed.Minutes}m"
                                 : $"{elapsed.Minutes}m {elapsed.Seconds}s");
        }
    }

    private void PollRoblox()
    {
        RobloxPresence presence;
        try
        {
            presence = Services.Input.DetectRoblox();
        }
        catch (Exception)
        {
            presence = RobloxPresence.None;
        }

        if (presence == _roblox) return;
        _roblox = presence;
        Raise(nameof(RobloxDetected));
        Raise(nameof(RobloxStatusText));
        Raise(nameof(RobloxDetail));
    }

    public override void Dispose()
    {
        _robloxPoll.Stop();
        base.Dispose();
    }
}
