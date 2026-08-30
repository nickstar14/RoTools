using RoTools.Models;

namespace RoTools.Services;

/// <summary>Stand-in used on unsupported platforms so the UI still runs.</summary>
public sealed class NullInputBackend : IInputBackend
{
    public string Name => "unavailable";

    public bool IsFunctional => false;

    public void PressKey(KeyDefinition key, TimeSpan hold) { }

    public void Click(ClickButton button) { }

    public RobloxPresence DetectRoblox() =>
        new(false, "Roblox detection is not implemented for this platform.");

    public bool FocusRoblox() => false;

    public PermissionState CheckPermissions() =>
        new(false, "Input injection is only implemented for Windows and macOS.");
}

public static class InputBackendFactory
{
    public static IInputBackend Create()
    {
        if (OperatingSystem.IsWindows()) return new WindowsInputBackend();
        if (OperatingSystem.IsMacOS()) return new MacInputBackend();
        return new NullInputBackend();
    }
}
