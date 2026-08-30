using System.Diagnostics;

namespace RoTools.Services;

/// <summary>
/// Shared lifecycle for the three automation engines.
///
/// Engines run on a background <see cref="Task"/> and publish their state
/// through plain volatile fields; the view models sample those on a dispatcher
/// timer. Nothing in here ever touches a UI object, which is what keeps the
/// engines testable and the UI thread free.
/// </summary>
public abstract class AutomationEngine : IDisposable
{
    private CancellationTokenSource? _cts;
    private Task? _worker;
    private volatile bool _running;

    protected AutomationEngine(IInputBackend input, LogService log)
    {
        Input = input;
        Log = log;
    }

    protected IInputBackend Input { get; }

    protected LogService Log { get; }

    public bool IsRunning => _running;

    /// <summary>Short line describing what the engine is doing right now.</summary>
    public string Status { get; protected set; } = "Idle";

    /// <summary>0-1 progress of the current cycle, or -1 when not applicable.</summary>
    public double Progress { get; protected set; } = -1;

    public DateTime? StartedAt { get; private set; }

    /// <summary>Raised on the worker thread once the engine has fully stopped.</summary>
    public event Action? Stopped;

    public void Start()
    {
        if (_running) return;

        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        _running = true;
        StartedAt = DateTime.Now;
        OnStarting();

        var token = _cts.Token;
        _worker = Task.Run(async () =>
        {
            try
            {
                await RunAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Normal stop.
            }
            catch (Exception ex)
            {
                Log.Error($"{Name} failed: {ex.Message}");
            }
            finally
            {
                _running = false;
                Status = "Idle";
                Progress = -1;
                OnStopped();
                Stopped?.Invoke();
            }
        }, CancellationToken.None);
    }

    public void Stop()
    {
        if (_cts is null) return;
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already torn down.
        }
    }

    public void Toggle()
    {
        if (_running) Stop();
        else Start();
    }

    public abstract string Name { get; }

    protected abstract Task RunAsync(CancellationToken token);

    protected virtual void OnStarting() { }

    protected virtual void OnStopped() { }

    /// <summary>
    /// Sleeps until <paramref name="target"/> on the supplied stopwatch. Long
    /// waits use Task.Delay; the last few milliseconds are spun so click rates
    /// stay honest despite the ~15 ms timer granularity on Windows.
    /// </summary>
    protected static async Task DelayUntilAsync(Stopwatch clock, TimeSpan target, CancellationToken token)
    {
        var remaining = target - clock.Elapsed;
        if (remaining <= TimeSpan.Zero) return;

        if (remaining > TimeSpan.FromMilliseconds(20))
        {
            await Task.Delay(remaining - TimeSpan.FromMilliseconds(12), token).ConfigureAwait(false);
        }

        while (clock.Elapsed < target)
        {
            token.ThrowIfCancellationRequested();
            Thread.SpinWait(80);
        }
    }

    public void Dispose()
    {
        Stop();
        try
        {
            _worker?.Wait(1500);
        }
        catch (Exception)
        {
            // Shutting down anyway.
        }
        _cts?.Dispose();
        GC.SuppressFinalize(this);
    }
}
