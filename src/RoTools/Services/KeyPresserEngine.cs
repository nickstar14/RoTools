using System.Diagnostics;
using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// Presses one key a fixed number of times across a fixed window -- the
/// "press X twenty times in fifteen seconds" tool.
///
/// The schedule is anchored rather than cumulative: press <c>i</c> is due at
/// <c>i x (seconds / count)</c> from the start of the burst, so a slow press
/// never drags the rest of the run with it and the burst really does take the
/// requested number of seconds. Jitter shifts individual presses off that grid
/// without moving the grid itself.
/// </summary>
public sealed class KeyPresserEngine : AutomationEngine
{
    public const int MaxCount = 100_000;
    public const double MaxSeconds = 24 * 60 * 60;

    private readonly Random _random = new();

    public KeyPresserEngine(IInputBackend input, LogService log) : base(input, log) { }

    public override string Name => "Key Presser";

    // Configuration (snapshotted when the run starts).
    public KeyDefinition Key { get; set; } = KeyCatalog.Get("x");
    public int Count { get; set; } = 20;
    public double Seconds { get; set; } = 15;
    public int HoldMilliseconds { get; set; } = 40;
    public int JitterPercent { get; set; } = 10;
    public bool Loop { get; set; }
    public bool FocusRoblox { get; set; }

    // Live state.
    public long PressCount { get; private set; }
    public int PressesThisBurst { get; private set; }
    public int BurstCount { get; private set; }
    public TimeSpan TimeRemaining { get; private set; }

    /// <summary>Gap between presses for the current configuration.</summary>
    public TimeSpan Interval => TimeSpan.FromSeconds(
        Seconds / Math.Max(1, Count));

    /// <summary>Presses per second for the current configuration.</summary>
    public double Rate => Seconds <= 0 ? 0 : Count / Seconds;

    protected override void OnStarting()
    {
        PressCount = 0;
        PressesThisBurst = 0;
        BurstCount = 0;
        Log.Info($"Key Presser started - {Key.Display} x{Count} over {Seconds:0.##}s " +
                 $"({Rate:0.##}/s{(Loop ? ", looping" : string.Empty)})");
    }

    protected override void OnStopped()
    {
        TimeRemaining = TimeSpan.Zero;
        Log.Warn($"Key Presser stopped after {PressCount:N0} presses.");
    }

    protected override async Task RunAsync(CancellationToken token)
    {
        var key = Key;
        var count = Math.Clamp(Count, 1, MaxCount);
        var seconds = Math.Clamp(Seconds, 0.05, MaxSeconds);
        var interval = TimeSpan.FromSeconds(seconds / count);
        var jitter = Math.Clamp(JitterPercent, 0, 90) / 100d;
        var hold = TimeSpan.FromMilliseconds(
            Math.Clamp(HoldMilliseconds, 0, Math.Max(1, interval.TotalMilliseconds * 0.6)));

        do
        {
            if (FocusRoblox && !Input.FocusRoblox())
            {
                Log.Warn("Roblox window not found, sending keys to the focused app.");
            }

            BurstCount++;
            PressesThisBurst = 0;

            var clock = Stopwatch.StartNew();
            for (var i = 0; i < count && !token.IsCancellationRequested; i++)
            {
                var due = interval * i;
                if (jitter > 0 && i > 0)
                {
                    var offset = (_random.NextDouble() * 2 - 1) * jitter * interval.TotalMilliseconds;
                    due += TimeSpan.FromMilliseconds(offset);
                    if (due < TimeSpan.Zero) due = TimeSpan.Zero;
                }

                await DelayUntilAsync(clock, due, token).ConfigureAwait(false);

                Input.PressKey(key, hold);
                PressCount++;
                PressesThisBurst = i + 1;

                Progress = (i + 1) / (double)count;
                TimeRemaining = TimeSpan.FromSeconds(Math.Max(0, seconds - clock.Elapsed.TotalSeconds));
                Status = $"{key.Display} - {i + 1} of {count}" +
                         (Loop ? $" (burst {BurstCount})" : string.Empty);
            }

            token.ThrowIfCancellationRequested();

            // Hold the tail of the window so a looped burst keeps the exact
            // requested rate instead of drifting faster every repetition.
            await DelayUntilAsync(clock, TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false);

            Log.Action($"Pressed {key.Display} {count}x in {clock.Elapsed.TotalSeconds:0.##}s");
        }
        while (Loop && !token.IsCancellationRequested);

        Status = "Finished";
        Progress = 1;
    }
}
