using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using RoTools.Services;

namespace RoTools.ViewModels;

public sealed class LogViewModel : ViewModelBase
{
    private readonly LogService _log;

    public LogViewModel(AppServices services)
    {
        _log = services.Log;
        ClearCommand = new RelayCommand(() => _log.Clear());
        OpenFolderCommand = new RelayCommand(OpenFolder);
    }

    public ObservableCollection<LogEntry> Entries => _log.Entries;

    public ICommand ClearCommand { get; }

    public ICommand OpenFolderCommand { get; }

    public string LogFilePath => _log.LogFilePath;

    private void OpenFolder()
    {
        try
        {
            var folder = Path.GetDirectoryName(_log.LogFilePath);
            if (folder is null) return;
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _log.Error($"Could not open the log folder: {ex.Message}");
        }
    }
}
