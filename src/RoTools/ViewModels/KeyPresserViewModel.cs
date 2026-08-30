using RoTools.Models;
using RoTools.Services;

namespace RoTools.ViewModels;

/// <summary>
/// The 2.0 headline feature: "press this key N times over D seconds".
/// Everything the user types is echoed back as a plain-English plan so the
/// resulting rate is never a surprise.
/// </summary>
public sealed class KeyPresserViewModel : ToolViewModel
{
    private readonly KeyPresserEngine _presser;

    private string _pressCount = "0";
    private string _burstProgress = string.Empty;

    public KeyPresserViewModel(AppServices services) : base(services.KeyPresser, services)
    {
        _presser = services.KeyPresser;
    }

    public IReadOnlyList<KeyDefinition> Keys { get; } = KeyCatalog.All;

    public KeyDefinition SelectedKey
    {
        get => KeyCatalog.Get(Services.Settings.KeyPresserKeyId);
        set
        {
            if (value is null || Services.Settings.KeyPresserKeyId == value.Id) return;
            Services.Settings.KeyPresserKeyId = value.Id;
            _presser.Key = value;
            Raise();
            RaisePlan();
            Persist();
        }
    }

    public decimal Count
    {
        get => Services.Settings.KeyPresserCount;
        set
        {
            var count = (int)Math.Clamp((int)value, 1, KeyPresserEngine.MaxCount);
            if (Services.Settings.KeyPresserCount == count) return;
            Services.Settings.KeyPresserCount = count;
            _presser.Count = count;
            Raise();
            RaisePlan();
            Persist();
        }
    }

    public decimal Seconds
    {
        get => (decimal)Services.Settings.KeyPresserSeconds;
        set
        {
            var seconds = Math.Clamp((double)value, 0.1, KeyPresserEngine.MaxSeconds);
            if (Math.Abs(Services.Settings.KeyPresserSeconds - seconds) < 0.001) return;
            Services.Settings.KeyPresserSeconds = seconds;
            _presser.Seconds = seconds;
            Raise();
            RaisePlan();
            Persist();
        }
    }

    public double HoldMilliseconds
    {
        get => Services.Settings.KeyPresserHoldMs;
        set
        {
            var hold = Math.Clamp((int)Math.Round(value), 0, 500);
            if (Services.Settings.KeyPresserHoldMs == hold) return;
            Services.Settings.KeyPresserHoldMs = hold;
            _presser.HoldMilliseconds = hold;
            Raise();
            Raise(nameof(HoldSummary));
            Persist();
        }
    }

    public double JitterPercent
    {
        get => Services.Settings.KeyPresserJitterPercent;
        set
        {
            var jitter = Math.Clamp((int)Math.Round(value), 0, 90);
            if (Services.Settings.KeyPresserJitterPercent == jitter) return;
            Services.Settings.KeyPresserJitterPercent = jitter;
            _presser.JitterPercent = jitter;
            Raise();
            Raise(nameof(JitterSummary));
            Persist();
        }
    }

    public bool Loop
    {
        get => Services.Settings.KeyPresserLoop;
        set
        {
            if (Services.Settings.KeyPresserLoop == value) return;
            Services.Settings.KeyPresserLoop = value;
            _presser.Loop = value;
            Raise();
            RaisePlan();
            Persist();
        }
    }

    public bool FocusRoblox
    {
        get => Services.Settings.KeyPresserFocusRoblox;
        set
        {
            if (Services.Settings.KeyPresserFocusRoblox == value) return;
            Services.Settings.KeyPresserFocusRoblox = value;
            _presser.FocusRoblox = value;
            Raise();
            Persist();
        }
    }

    /// <summary>The sentence under the inputs: what is actually going to happen.</summary>
    public string Plan
    {
        get
        {
            var count = Services.Settings.KeyPresserCount;
            var seconds = Services.Settings.KeyPresserSeconds;
            var key = SelectedKey.Display;
            var interval = seconds / Math.Max(1, count);
            var rate = seconds <= 0 ? 0 : count / seconds;

            var gap = interval >= 1
                ? $"{interval:0.##} s"
                : $"{interval * 1000:0} ms";

            return $"{key} pressed {count} time{(count == 1 ? string.Empty : "s")} over " +
                   $"{seconds:0.##} second{(Math.Abs(seconds - 1) < 0.01 ? string.Empty : "s")} - " +
                   $"one press every {gap} ({rate:0.##} per second)." +
                   (Services.Settings.KeyPresserLoop ? " Repeats until stopped." : string.Empty);
        }
    }

    public string HoldSummary => Services.Settings.KeyPresserHoldMs == 0
        ? "Instant tap"
        : $"Each press held for {Services.Settings.KeyPresserHoldMs} ms";

    public string JitterSummary => Services.Settings.KeyPresserJitterPercent == 0
        ? "Perfectly even timing"
        : $"Timing varies by up to {Services.Settings.KeyPresserJitterPercent}%";

    public string PressCountText
    {
        get => _pressCount;
        private set => Set(ref _pressCount, value);
    }

    public string BurstProgress
    {
        get => _burstProgress;
        private set => Set(ref _burstProgress, value);
    }

    protected override void PushConfiguration()
    {
        _presser.Key = SelectedKey;
        _presser.Count = Services.Settings.KeyPresserCount;
        _presser.Seconds = Services.Settings.KeyPresserSeconds;
        _presser.HoldMilliseconds = Services.Settings.KeyPresserHoldMs;
        _presser.JitterPercent = Services.Settings.KeyPresserJitterPercent;
        _presser.Loop = Services.Settings.KeyPresserLoop;
        _presser.FocusRoblox = Services.Settings.KeyPresserFocusRoblox;
    }

    protected override void SampleCore()
    {
        PressCountText = _presser.PressCount.ToString("N0");
        BurstProgress = _presser.IsRunning
            ? $"{_presser.PressesThisBurst} of {Services.Settings.KeyPresserCount} in this burst - " +
              $"{_presser.TimeRemaining.TotalSeconds:0.#}s left"
            : string.Empty;
    }

    private void RaisePlan()
    {
        Raise(nameof(Plan));
        Raise(nameof(HoldSummary));
    }
}
