using RoTools.Models;

namespace RoTools.Services;

/// <summary>
/// What the Roblox probe found. <see cref="Detail"/> names the evidence so the UI
/// can say *why* it thinks Roblox is running - a background process left behind by
/// a crashed session looks identical to a live game unless you spell it out.
/// </summary>
public readonly record struct RobloxPresence(bool Running, string Detail)
{
    public static RobloxPresence None => new(false, "No Roblox window or process found.");
}

/// <summary>Result of a permission probe (macOS Accessibility, mostly).</summary>
public readonly record struct PermissionState(bool Granted, string? Message)
{
    public static PermissionState Ok => new(true, null);
}

/// <summary>
/// Platform-native input injection. Implementations must be safe to call from
/// a background thread and must never throw for a routine failure.
/// </summary>
public interface IInputBackend
{
    /// <summary>Short human-readable backend name, e.g. "SendInput - X64".</summary>
    string Name { get; }

    /// <summary>False when the platform is unsupported and calls are no-ops.</summary>
    bool IsFunctional { get; }

    void PressKey(KeyDefinition key, TimeSpan hold);

    void Click(ClickButton button);

    /// <summary>Looks for Roblox and reports what it matched on.</summary>
    RobloxPresence DetectRoblox();

    bool IsRobloxRunning() => DetectRoblox().Running;

    /// <summary>Brings the Roblox window to the front. Returns false if not found.</summary>
    bool FocusRoblox();

    PermissionState CheckPermissions();
}
