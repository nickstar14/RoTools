using System.Text.Json;
using System.Text.Json.Serialization;
using RoTools.Models;

namespace RoTools.Services;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(AppSettings))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Loads and saves <see cref="AppSettings"/>. Saves are debounced so that
/// dragging a slider does not hammer the disk.
/// </summary>
public sealed class SettingsService
{
    public static string ConfigDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rotools");

    // Deliberately not "settings.json": that file belongs to RoTools v1, which
    // used a different (snake_case) schema. Leaving it alone means a v1 install
    // keeps working and nothing of the user's is silently rewritten.
    private static string SettingsPath => Path.Combine(ConfigDirectory, "settings.v2.json");

    private readonly object _gate = new();
    private Timer? _debounce;

    public AppSettings Current { get; private set; } = new();

    public AppSettings Load()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonSerializer.Deserialize(json, SettingsJsonContext.Default.AppSettings);
                if (loaded is not null) Current = loaded;
            }
        }
        catch (Exception)
        {
            Current = new AppSettings();
        }
        return Current;
    }

    /// <summary>Writes within a second, coalescing rapid successive calls.</summary>
    public void SaveDeferred()
    {
        lock (_gate)
        {
            _debounce?.Dispose();
            _debounce = new Timer(_ => Save(), null, 800, Timeout.Infinite);
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDirectory);
            var json = JsonSerializer.Serialize(Current, SettingsJsonContext.Default.AppSettings);
            var temp = SettingsPath + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, SettingsPath, overwrite: true);
        }
        catch (Exception)
        {
            // Settings are a convenience; never let a write failure kill a run.
        }
    }
}
