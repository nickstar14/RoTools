using System.Runtime.InteropServices;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using RoTools.Services;
using RoTools.Services.Updates;

namespace RoTools.ViewModels;

public sealed class AboutViewModel : ViewModelBase
{
    private readonly AppServices _services;

    private string _updateStatus = "Not checked yet.";
    private UpdateStage _stage = UpdateStage.Idle;
    private ReleaseInfo? _release;
    private string? _downloadedPayload;
    private double _progress;
    private bool _busy;

    public AboutViewModel(AppServices services)
    {
        _services = services;

        CheckUpdatesCommand = new RelayCommand(() => _ = CheckAsync());
        InstallUpdateCommand = new RelayCommand(() => _ = DownloadAndInstallAsync());
        OpenReleasesCommand = new RelayCommand(() => _services.Updates.OpenReleasesPage());

        if (services.Settings.CheckUpdatesOnLaunch) _ = CheckAsync();
    }

    // ── identity ─────────────────────────────────────────────────────────
    public string Version => AppServices.Version;

    public bool IsPreRelease => Version.Contains('-');

    public string PlatformSummary =>
        $"{RuntimeInformation.OSDescription.Trim()} - {RuntimeInformation.OSArchitecture}";

    public string BackendSummary => _services.Input.Name;

    public string HotkeySummary => _services.Hotkey.Unavailable is { } reason
        ? reason
        : $"{AppServices.EmergencyKey.Display} stops every tool, even while Roblox has focus.";

    public string ConfigFolder => SettingsService.ConfigDirectory;

    // ── updates ──────────────────────────────────────────────────────────
    public ICommand CheckUpdatesCommand { get; }

    public ICommand InstallUpdateCommand { get; }

    public ICommand OpenReleasesCommand { get; }

    public string UpdateStatus
    {
        get => _updateStatus;
        private set => Set(ref _updateStatus, value);
    }

    public double DownloadProgress
    {
        get => _progress;
        private set => Set(ref _progress, value);
    }

    public bool IsDownloading => _stage is UpdateStage.Downloading or UpdateStage.Verifying;

    public bool IsBusy
    {
        get => _busy;
        private set
        {
            if (!Set(ref _busy, value)) return;
            Raise(nameof(IsIdle));
        }
    }

    public bool IsIdle => !_busy;

    /// <summary>Shows the install button only when there is something to install.</summary>
    public bool CanInstall => _release is not null
                              && _stage is UpdateStage.Available or UpdateStage.ReadyToInstall
                              && UpdateManager.CanSelfInstall;

    public string InstallButtonText => _stage == UpdateStage.ReadyToInstall
        ? "Install and restart"
        : "Download and install";

    public bool IncludeBetaUpdates
    {
        get => _services.Settings.IncludeBetaUpdates;
        set
        {
            if (_services.Settings.IncludeBetaUpdates == value) return;
            _services.Settings.IncludeBetaUpdates = value;
            _services.SettingsStore.SaveDeferred();
            Raise();
            _ = CheckAsync();
        }
    }

    public bool CheckUpdatesOnLaunch
    {
        get => _services.Settings.CheckUpdatesOnLaunch;
        set
        {
            if (_services.Settings.CheckUpdatesOnLaunch == value) return;
            _services.Settings.CheckUpdatesOnLaunch = value;
            _services.SettingsStore.SaveDeferred();
            Raise();
        }
    }

    private async Task CheckAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        SetStage(UpdateStage.Checking);
        UpdateStatus = "Checking GitHub for a newer release...";

        var result = await _services.Updates
            .CheckAsync(Version, IncludeBetaUpdates)
            .ConfigureAwait(true);

        _release = result.Stage == UpdateStage.Available ? result.Release : null;
        UpdateStatus = result.Message;
        SetStage(result.Stage);

        if (result.Stage == UpdateStage.Available && result.Release is not null)
            _services.Log.Info($"Update available: {result.Release.Version}");

        IsBusy = false;
    }

    private async Task DownloadAndInstallAsync()
    {
        if (_release is null || IsBusy) return;

        // Second press, with a verified file already on disk: go straight to install.
        if (_stage == UpdateStage.ReadyToInstall && _downloadedPayload is not null)
        {
            Install(_downloadedPayload);
            return;
        }

        IsBusy = true;
        DownloadProgress = 0;
        SetStage(UpdateStage.Downloading);
        UpdateStatus = $"Downloading {_release.Version}...";

        try
        {
            var progress = new Progress<double>(value =>
            {
                DownloadProgress = value * 100;
                if (value >= 0.999 && _stage == UpdateStage.Downloading)
                {
                    SetStage(UpdateStage.Verifying);
                    UpdateStatus = "Verifying the download...";
                }
            });

            _downloadedPayload = await _services.Updates
                .DownloadAsync(_release, progress)
                .ConfigureAwait(true);

            DownloadProgress = 100;
            SetStage(UpdateStage.ReadyToInstall);
            UpdateStatus = $"{_release.Version} is downloaded and verified.";
            IsBusy = false;

            Install(_downloadedPayload);
        }
        catch (Exception ex)
        {
            SetStage(UpdateStage.Failed);
            UpdateStatus = ex.Message;
            _services.Log.Error($"Update failed: {ex.Message}");
            IsBusy = false;
        }
    }

    private void Install(string payload)
    {
        SetStage(UpdateStage.Installing);
        UpdateStatus = "Starting the installer...";

        _services.EmergencyStop();
        _services.SettingsStore.Save();

        if (!_services.Updates.StartInstall(payload))
        {
            SetStage(UpdateStage.Failed);
            UpdateStatus = "Could not start the installer. The download is in " +
                           UpdateManager.DownloadDirectory;
            return;
        }

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.Shutdown();
        else
            Environment.Exit(0);
    }

    private void SetStage(UpdateStage stage)
    {
        _stage = stage;
        Raise(nameof(IsDownloading));
        Raise(nameof(CanInstall));
        Raise(nameof(InstallButtonText));
    }

    // ── appearance ───────────────────────────────────────────────────────
    public IReadOnlyList<string> Themes { get; } = new[] { "System", "Light", "Dark" };

    public string SelectedTheme
    {
        get
        {
            var value = _services.Settings.Theme;
            return value.Length == 0
                ? "System"
                : char.ToUpperInvariant(value[0]) + value[1..].ToLowerInvariant();
        }
        set
        {
            if (string.IsNullOrEmpty(value) || SelectedTheme == value) return;
            _services.Settings.Theme = value.ToLowerInvariant();
            _services.SettingsStore.SaveDeferred();
            ApplyTheme(_services.Settings.Theme);
            Raise();
        }
    }

    public bool EmergencyHotkeyEnabled
    {
        get => _services.Settings.EmergencyHotkeyEnabled;
        set
        {
            if (_services.Settings.EmergencyHotkeyEnabled == value) return;
            _services.Settings.EmergencyHotkeyEnabled = value;
            _services.SettingsStore.SaveDeferred();
            _services.StartHotkey();
            Raise();
            Raise(nameof(HotkeySummary));
        }
    }

    public static void ApplyTheme(string theme) =>
        Application.Current!.RequestedThemeVariant = theme.ToLowerInvariant() switch
        {
            "light" => ThemeVariant.Light,
            "dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
}
