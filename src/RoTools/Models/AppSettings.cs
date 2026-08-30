namespace RoTools.Models;

/// <summary>Everything persisted to <c>~/.rotools/settings.json</c>.</summary>
public sealed class AppSettings
{
    // Appearance
    public string Theme { get; set; } = "system";     // system | light | dark
    public bool GlassEffects { get; set; } = true;

    // AFK Mover
    public int AfkMinMinutes { get; set; } = 2;
    public int AfkMaxMinutes { get; set; } = 7;
    public bool AfkFocusRoblox { get; set; } = true;
    public bool AfkRequireRoblox { get; set; } = true;

    // Auto Clicker
    public int ClickerCps { get; set; } = 5;
    public int ClickerDurationMinutes { get; set; }          // 0 = unlimited
    public string ClickerButton { get; set; } = "left";      // left | right | middle

    // Key Presser
    public string KeyPresserKeyId { get; set; } = "x";
    public int KeyPresserCount { get; set; } = 20;
    public double KeyPresserSeconds { get; set; } = 15;
    public int KeyPresserHoldMs { get; set; } = 40;
    public int KeyPresserJitterPercent { get; set; } = 10;
    public bool KeyPresserLoop { get; set; }
    public bool KeyPresserFocusRoblox { get; set; }

    // General
    public bool EmergencyHotkeyEnabled { get; set; } = true;
    public bool CheckUpdatesOnLaunch { get; set; } = true;

    /// <summary>Betas ship as GitHub pre-releases; 2.0 is itself one, so this
    /// defaults on. Turning it off follows the stable channel only.</summary>
    public bool IncludeBetaUpdates { get; set; } = true;

    public AppSettings Clone() => (AppSettings)MemberwiseClone();
}
