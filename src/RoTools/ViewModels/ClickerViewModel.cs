using RoTools.Models;
using RoTools.Services;

namespace RoTools.ViewModels;

public sealed class ClickerViewModel : ToolViewModel
{
    private readonly ClickerEngine _clicker;

    private string _clickCount = "0";
    private string _remaining = string.Empty;

    public ClickerViewModel(AppServices services) : base(services.Clicker, services)
    {
        _clicker = services.Clicker;
    }

    public int MinCps => ClickerEngine.MinCps;

    public int MaxCps => ClickerEngine.MaxCps;

    public IReadOnlyList<string> Buttons { get; } = new[] { "Left", "Right", "Middle" };

    public double Cps
    {
        get => Services.Settings.ClickerCps;
        set
        {
            var cps = Math.Clamp((int)Math.Round(value), ClickerEngine.MinCps, ClickerEngine.MaxCps);
            if (Services.Settings.ClickerCps == cps) return;
            Services.Settings.ClickerCps = cps;
            _clicker.Cps = cps;
            Raise();
            Raise(nameof(RateSummary));
            Persist();
        }
    }

    public double DurationMinutes
    {
        get => Services.Settings.ClickerDurationMinutes;
        set
        {
            var minutes = Math.Clamp((int)Math.Round(value), 0, 240);
            if (Services.Settings.ClickerDurationMinutes == minutes) return;
            Services.Settings.ClickerDurationMinutes = minutes;
            _clicker.DurationMinutes = minutes;
            Raise();
            Raise(nameof(DurationSummary));
            Persist();
        }
    }

    public string SelectedButton
    {
        get
        {
            var value = Services.Settings.ClickerButton;
            return value.Length == 0
                ? "Left"
                : char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
        }
        set
        {
            if (string.IsNullOrEmpty(value) || SelectedButton == value) return;
            Services.Settings.ClickerButton = value.ToLowerInvariant();
            _clicker.Button = Enum.TryParse<ClickButton>(value, true, out var button)
                ? button
                : ClickButton.Left;
            Raise();
            Persist();
        }
    }

    public string RateSummary =>
        $"{Services.Settings.ClickerCps} clicks per second " +
        $"({1000d / Math.Max(1, Services.Settings.ClickerCps):0} ms apart)";

    public string DurationSummary => Services.Settings.ClickerDurationMinutes == 0
        ? "Runs until you stop it"
        : $"Stops automatically after {Services.Settings.ClickerDurationMinutes} minute" +
          (Services.Settings.ClickerDurationMinutes == 1 ? string.Empty : "s");

    public string ClickCount
    {
        get => _clickCount;
        private set => Set(ref _clickCount, value);
    }

    public string Remaining
    {
        get => _remaining;
        private set => Set(ref _remaining, value);
    }

    protected override void PushConfiguration()
    {
        _clicker.Cps = Services.Settings.ClickerCps;
        _clicker.DurationMinutes = Services.Settings.ClickerDurationMinutes;
        _clicker.Button = Enum.TryParse<ClickButton>(Services.Settings.ClickerButton, true, out var button)
            ? button
            : ClickButton.Left;
    }

    protected override void SampleCore()
    {
        ClickCount = _clicker.ClickCount.ToString("N0");
        Remaining = _clicker.IsRunning && Services.Settings.ClickerDurationMinutes > 0
            ? $"{(int)_clicker.TimeRemaining.TotalMinutes}:{_clicker.TimeRemaining.Seconds:00} remaining"
            : string.Empty;
    }
}
