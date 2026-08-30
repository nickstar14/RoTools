using System.Collections.ObjectModel;
using System.Text;
using Avalonia.Threading;

namespace RoTools.Services;

public enum LogKind
{
    Info,
    Action,
    Warning,
    Error,
}

public sealed record LogEntry(DateTime Timestamp, LogKind Kind, string Message)
{
    public string Time => Timestamp.ToString("HH:mm:ss");

    public override string ToString() => $"[{Timestamp:HH:mm:ss}] {Kind,-7} {Message}";
}

/// <summary>
/// In-memory activity log bound to the Log page, mirrored to a daily file in
/// <c>~/.rotools/logs</c>. Safe to call from any thread.
/// </summary>
public sealed class LogService
{
    private const int MaxEntries = 500;

    private readonly object _fileGate = new();
    private readonly string _logDirectory =
        Path.Combine(SettingsService.ConfigDirectory, "logs");

    public ObservableCollection<LogEntry> Entries { get; } = new();

    public event EventHandler<LogEntry>? Appended;

    public void Info(string message) => Add(LogKind.Info, message);

    public void Action(string message) => Add(LogKind.Action, message);

    public void Warn(string message) => Add(LogKind.Warning, message);

    public void Error(string message) => Add(LogKind.Error, message);

    public void Add(LogKind kind, string message)
    {
        var entry = new LogEntry(DateTime.Now, kind, message);
        WriteToFile(entry);

        if (Dispatcher.UIThread.CheckAccess()) Append(entry);
        else Dispatcher.UIThread.Post(() => Append(entry));
    }

    public void Clear()
    {
        if (Dispatcher.UIThread.CheckAccess()) Entries.Clear();
        else Dispatcher.UIThread.Post(Entries.Clear);
    }

    public string LogFilePath =>
        Path.Combine(_logDirectory, $"rotools-{DateTime.Now:yyyy-MM-dd}.log");

    private void Append(LogEntry entry)
    {
        Entries.Add(entry);
        while (Entries.Count > MaxEntries) Entries.RemoveAt(0);
        Appended?.Invoke(this, entry);
    }

    private void WriteToFile(LogEntry entry)
    {
        try
        {
            lock (_fileGate)
            {
                Directory.CreateDirectory(_logDirectory);
                File.AppendAllText(LogFilePath, entry + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception)
        {
            // Logging must never take the app down.
        }
    }
}
