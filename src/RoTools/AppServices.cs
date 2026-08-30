using System.Reflection;
using RoTools.Models;
using RoTools.Services;
using RoTools.Services.Updates;

namespace RoTools;

/// <summary>
/// Composition root. One instance is created at startup and handed to the
/// window; there is no DI container because there is nothing here worth the
/// indirection.
/// </summary>
public sealed class AppServices : IDisposable
{
    public static AppServices Current { get; } = new();

    private AppServices()
    {
        SettingsStore = new SettingsService();
        Settings = SettingsStore.Load();
        Log = new LogService();
        Input = InputBackendFactory.Create();
        Updates = new UpdateManager(Log);

        Afk = new AfkEngine(Input, Log);
        Clicker = new ClickerEngine(Input, Log);
        KeyPresser = new KeyPresserEngine(Input, Log);
        Hotkey = HotkeyService.Create();

        ApplySettingsToEngines();
    }

    public SettingsService SettingsStore { get; }

    public AppSettings Settings { get; }

    public LogService Log { get; }

    public IInputBackend Input { get; }

    public UpdateManager Updates { get; }

    public AfkEngine Afk { get; }

    public ClickerEngine Clicker { get; }

    public KeyPresserEngine KeyPresser { get; }

    public IHotkeyService Hotkey { get; }

    /// <summary>The full SemVer string, pre-release tag included.</summary>
    public static string Version =>
        typeof(AppServices).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "2.0.0";

    public static KeyDefinition EmergencyKey { get; } = KeyCatalog.Get("f6");

    public void StartHotkey()
    {
        if (!Settings.EmergencyHotkeyEnabled)
        {
            Hotkey.Stop();
            return;
        }

        Hotkey.Pressed -= EmergencyStop;
        Hotkey.Pressed += EmergencyStop;
        Hotkey.Start(EmergencyKey);

        if (Hotkey.Unavailable is { } reason) Log.Warn($"Emergency hotkey unavailable: {reason}");
        else Log.Info($"Emergency stop armed on {EmergencyKey.Display}.");
    }

    /// <summary>Stops every engine at once. Safe to call from any thread.</summary>
    public void EmergencyStop()
    {
        var stopped = Afk.IsRunning || Clicker.IsRunning || KeyPresser.IsRunning;
        Afk.Stop();
        Clicker.Stop();
        KeyPresser.Stop();
        if (stopped) Log.Warn($"Emergency stop ({EmergencyKey.Display}) - all tools halted.");
    }

    private void ApplySettingsToEngines()
    {
        Afk.MinMinutes = Settings.AfkMinMinutes;
        Afk.MaxMinutes = Settings.AfkMaxMinutes;
        Afk.FocusRoblox = Settings.AfkFocusRoblox;
        Afk.RequireRoblox = Settings.AfkRequireRoblox;

        Clicker.Cps = Settings.ClickerCps;
        Clicker.DurationMinutes = Settings.ClickerDurationMinutes;
        Clicker.Button = Enum.TryParse<ClickButton>(Settings.ClickerButton, true, out var button)
            ? button
            : ClickButton.Left;

        KeyPresser.Key = KeyCatalog.Get(Settings.KeyPresserKeyId);
        KeyPresser.Count = Settings.KeyPresserCount;
        KeyPresser.Seconds = Settings.KeyPresserSeconds;
        KeyPresser.HoldMilliseconds = Settings.KeyPresserHoldMs;
        KeyPresser.JitterPercent = Settings.KeyPresserJitterPercent;
        KeyPresser.Loop = Settings.KeyPresserLoop;
        KeyPresser.FocusRoblox = Settings.KeyPresserFocusRoblox;
    }

    public void Dispose()
    {
        Afk.Dispose();
        Clicker.Dispose();
        KeyPresser.Dispose();
        Hotkey.Dispose();
        SettingsStore.Save();
    }
}
