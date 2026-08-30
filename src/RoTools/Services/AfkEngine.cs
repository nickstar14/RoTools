using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// Keeps a Roblox session alive by sending short bursts of movement keys at
/// randomised intervals. Roblox disconnects at roughly 20 minutes of idle
/// time, hence the hard 18 minute ceiling.
/// </summary>
public sealed class AfkEngine : AutomationEngine
{
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 18;

    private static readonly string[] MovementKeys = { "w", "a", "s", "d", "space" };

    private readonly Random _random = new();
    private readonly List<string> _recentPatterns = new();

    public AfkEngine(IInputBackend input, LogService log) : base(input, log) { }

    public override string Name => "AFK Mover";

    // Configuration, read at the top of each wait cycle so edits apply live.
    public int MinMinutes { get; set; } = 2;
    public int MaxMinutes { get; set; } = 7;
    public bool FocusRoblox { get; set; } = true;
    public bool RequireRoblox { get; set; } = true;

    // Live state sampled by the view model.
    public int ActionCount { get; private set; }
    public TimeSpan TimeToNextAction { get; private set; }

    protected override void OnStarting()
    {
        ActionCount = 0;
        _recentPatterns.Clear();
        Log.Info($"AFK Mover started - every {MinMinutes}-{MaxMinutes} min");
    }

    protected override void OnStopped()
    {
        TimeToNextAction = TimeSpan.Zero;
        Log.Warn("AFK Mover stopped.");
    }

    protected override async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var min = Math.Clamp(MinMinutes, MinIntervalMinutes, MaxIntervalMinutes);
            var max = Math.Clamp(Math.Max(min, MaxMinutes), MinIntervalMinutes, MaxIntervalMinutes);
            var total = TimeSpan.FromSeconds(_random.Next(min * 60, max * 60 + 1));

            var remaining = total;
            while (remaining > TimeSpan.Zero && !token.IsCancellationRequested)
            {
                TimeToNextAction = remaining;
                Progress = 1 - (remaining.TotalSeconds / total.TotalSeconds);
                Status = $"Next action in {Format(remaining)}";
                await Task.Delay(TimeSpan.FromSeconds(1), token).ConfigureAwait(false);
                remaining -= TimeSpan.FromSeconds(1);
            }

            token.ThrowIfCancellationRequested();
            await PerformActionAsync(token).ConfigureAwait(false);
        }
    }

    private async Task PerformActionAsync(CancellationToken token)
    {
        if (RequireRoblox && !Input.IsRobloxRunning())
        {
            Status = "Waiting - Roblox is not running";
            Log.Warn("Roblox not running, action skipped.");
            return;
        }

        if (FocusRoblox) Input.FocusRoblox();

        Status = "Sending keys";
        var pattern = NextPattern();
        foreach (var (keyId, hold) in pattern)
        {
            token.ThrowIfCancellationRequested();
            Input.PressKey(KeyCatalog.Get(keyId), hold);
            await Task.Delay(_random.Next(40, 140), token).ConfigureAwait(false);
        }

        ActionCount++;
        Log.Action($"Moved - {string.Join(", ", pattern.Select(p => p.KeyId.ToUpperInvariant()))}");
    }

    /// <summary>
    /// Two to seven keys, 70% short taps and 30% long holds, never repeating
    /// one of the last ten patterns. The variety is what makes the movement
    /// look human rather than scripted.
    /// </summary>
    private List<(string KeyId, TimeSpan Hold)> NextPattern()
    {
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var pattern = new List<(string KeyId, TimeSpan Hold)>();
            var length = _random.Next(2, 8);
            for (var i = 0; i < length; i++)
            {
                var key = MovementKeys[_random.Next(MovementKeys.Length)];
                var hold = _random.NextDouble() < 0.7
                    ? TimeSpan.FromMilliseconds(_random.Next(100, 500))
                    : TimeSpan.FromMilliseconds(_random.Next(500, 1800));
                pattern.Add((key, hold));
            }

            var signature = string.Join("|", pattern.Select(p => p.KeyId));
            if (_recentPatterns.Contains(signature)) continue;

            _recentPatterns.Add(signature);
            if (_recentPatterns.Count > 10) _recentPatterns.RemoveAt(0);
            return pattern;
        }

        return new List<(string, TimeSpan)> { ("space", TimeSpan.FromMilliseconds(120)) };
    }

    private static string Format(TimeSpan value) =>
        value.TotalHours >= 1
            ? $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}"
            : $"{value.Minutes}:{value.Seconds:00}";
}
