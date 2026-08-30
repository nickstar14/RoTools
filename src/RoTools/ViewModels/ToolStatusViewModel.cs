using RoTools.Services;

namespace RoTools.ViewModels;

/// <summary>
/// One line of the sidebar's always-visible status panel. Every tool gets a row,
/// on every page, so "what is running right now" never depends on which page you
/// happen to be looking at.
/// </summary>
public sealed class ToolStatusViewModel : ViewModelBase
{
    private readonly AutomationEngine _engine;
    private readonly Func<AutomationEngine, string> _describe;

    private bool _isRunning;
    private string _detail = "Idle";

    public ToolStatusViewModel(AutomationEngine engine, Func<AutomationEngine, string> describe)
    {
        _engine = engine;
        _describe = describe;
    }

    public string Name => _engine.Name;

    public bool IsRunning
    {
        get => _isRunning;
        private set => Set(ref _isRunning, value);
    }

    /// <summary>The one number that matters for this tool while it runs.</summary>
    public string Detail
    {
        get => _detail;
        private set => Set(ref _detail, value);
    }

    public void Refresh()
    {
        IsRunning = _engine.IsRunning;
        Detail = _engine.IsRunning ? _describe(_engine) : "Idle";
    }
}
