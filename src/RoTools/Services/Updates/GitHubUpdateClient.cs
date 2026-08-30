using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RoTools.Services.Updates;

/// <summary>One downloadable file attached to a release.</summary>
public sealed record ReleaseAsset(string Name, string Url, long Size);

/// <summary>A published GitHub release, reduced to what the updater needs.</summary>
public sealed record ReleaseInfo(
    string Version,
    bool PreRelease,
    string PageUrl,
    IReadOnlyList<ReleaseAsset> Assets)
{
    /// <summary>The installer or archive this platform should download.</summary>
    public ReleaseAsset? FindPayload()
    {
        // Windows updates through the installer: it owns the Start menu entry and
        // the uninstall record, so an in-place file swap would leave those stale.
        // macOS updates from the .zip, because a .dmg needs a human to drag it.
        if (OperatingSystem.IsWindows())
            return Match("-win-x64-setup.exe") ?? Match("win-x64-setup.exe");
        if (OperatingSystem.IsMacOS())
            return Match("-macos-arm64.zip") ?? Match("macos-arm64.zip");
        return null;
    }

    public ReleaseAsset? FindChecksums() => Match("SHA256SUMS.txt");

    private ReleaseAsset? Match(string suffix) =>
        Assets.FirstOrDefault(a => a.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
}

// ── wire format ──────────────────────────────────────────────────────────
internal sealed class GhRelease
{
    [JsonPropertyName("tag_name")] public string? TagName { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("prerelease")] public bool PreRelease { get; set; }
    [JsonPropertyName("html_url")] public string? HtmlUrl { get; set; }
    [JsonPropertyName("assets")] public List<GhAsset>? Assets { get; set; }
}

internal sealed class GhAsset
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("browser_download_url")] public string? Url { get; set; }
    [JsonPropertyName("size")] public long Size { get; set; }
}

[JsonSerializable(typeof(List<GhRelease>))]
internal partial class GitHubJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Reads the repository's releases. Unauthenticated, so it is subject to GitHub's
/// 60-requests-per-hour-per-IP limit; the app only calls it on demand and once at
/// startup, which is nowhere near that.
/// </summary>
public sealed class GitHubUpdateClient
{
    private const string ApiRoot = "https://api.github.com";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("RoTools", AppServices.Version.Split('-')[0]));
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    public string Owner { get; init; } = UpdateSettings.RepositoryOwner;

    public string Repository { get; init; } = UpdateSettings.RepositoryName;

    public string ReleasesPageUrl => $"https://github.com/{Owner}/{Repository}/releases";

    /// <summary>
    /// Highest-versioned published release, ignoring drafts and - unless asked -
    /// pre-releases. "Highest" is a SemVer comparison rather than "most recent",
    /// so a hotfix published after a beta cannot pull users backwards.
    /// </summary>
    public async Task<ReleaseInfo?> FindLatestAsync(bool includePreRelease, CancellationToken token = default)
    {
        var url = $"{ApiRoot}/repos/{Owner}/{Repository}/releases?per_page=25";
        await using var stream = await Http.GetStreamAsync(url, token).ConfigureAwait(false);

        var releases = await JsonSerializer
            .DeserializeAsync(stream, GitHubJsonContext.Default.ListGhRelease, token)
            .ConfigureAwait(false);
        if (releases is null) return null;

        ReleaseInfo? best = null;
        foreach (var release in releases)
        {
            if (release.Draft) continue;
            if (release.PreRelease && !includePreRelease) continue;

            var tag = (release.TagName ?? release.Name ?? string.Empty).Trim();
            if (tag.Length == 0) continue;
            var version = tag.TrimStart('v', 'V');

            var assets = (release.Assets ?? new List<GhAsset>())
                .Where(a => !string.IsNullOrEmpty(a.Name) && !string.IsNullOrEmpty(a.Url))
                .Select(a => new ReleaseAsset(a.Name!, a.Url!, a.Size))
                .ToList();

            var candidate = new ReleaseInfo(version, release.PreRelease,
                release.HtmlUrl ?? ReleasesPageUrl, assets);

            if (best is null || SemVersion.Compare(candidate.Version, best.Version) > 0)
                best = candidate;
        }

        return best;
    }

    public static async Task<string> GetStringAsync(string url, CancellationToken token) =>
        await Http.GetStringAsync(url, token).ConfigureAwait(false);

    public static Task<HttpResponseMessage> GetStreamResponseAsync(string url, CancellationToken token) =>
        Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
}

public static class UpdateSettings
{
    // Change these two if the repository is renamed or moved.
    public const string RepositoryOwner = "nickstar14";
    public const string RepositoryName = "RoTools";
}
