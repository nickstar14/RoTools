using System.Diagnostics;
using RoTools.Models;

namespace RoTools.Services;

/// <summary>Fixed-rate auto clicker with an optional run length.</summary>
public sealed class ClickerEngine : AutomationEngine
{
    public const int MinCps = 1;
    public const int MaxCps = 25;

    public ClickerEngine(IInputBackend input, LogService log) : base(input, log) { }

    public override string Name => "Auto Clicker";

    public int Cps { get; set; } = 5;

    /// <summary>0 means "run until stopped".</summary>
    public int DurationMinutes { get; set; }

    public ClickButton Button { get; set; } = ClickButton.Left;

    public long ClickCount { get; private set; }

    public TimeSpan TimeRemaining { get; private set; }

    protected override void OnStarting()
    {
        ClickCount = 0;
        var length = DurationMinutes > 0 ? $"{DurationMinutes} min" : "unlimited";
        Log.Info($"Auto Clicker started - {Math.Clamp(Cps, MinCps, MaxCps)} cps, {length}, {Button} button");
    }

    protected override void OnStopped()
    {
        TimeRemaining = TimeSpan.Zero;
        Log.Warn($"Auto Clicker stopped after {ClickCount:N0} clicks.");
    }

    protected override async Task RunAsync(CancellationToken token)
    {
        var cps = Math.Clamp(Cps, MinCps, MaxCps);
        var interval = TimeSpan.FromSeconds(1d / cps);
        var duration = DurationMinutes > 0 ? TimeSpan.FromMinutes(DurationMinutes) : TimeSpan.Zero;

        var clock = Stopwatch.StartNew();
        var index = 0L;

        while (!token.IsCancellationRequested)
        {
            if (duration > TimeSpan.Zero && clock.Elapsed >= duration)
            {
                Log.Info($"Auto Clicker finished its {DurationMinutes} minute run.");
                return;
            }

            Input.Click(Button);
            ClickCount++;
            index++;

            if (duration > TimeSpan.Zero)
            {
                TimeRemaining = duration - clock.Elapsed;
                Progress = Math.Clamp(clock.Elapsed / duration, 0, 1);
                Status = $"{ClickCount:N0} clicks - {Format(TimeRemaining)} left";
            }
            else
            {
                Progress = -1;
                Status = $"{ClickCount:N0} clicks - {cps} per second";
            }

            // Anchored schedule: the nth click is due at n * interval from the
            // start, so a slow click never pushes every later one back.
            await DelayUntilAsync(clock, interval * index, token).ConfigureAwait(false);
        }
    }

    private static string Format(TimeSpan value) =>
        value < TimeSpan.Zero ? "0:00" : $"{(int)value.TotalMinutes}:{value.Seconds:00}";
}
