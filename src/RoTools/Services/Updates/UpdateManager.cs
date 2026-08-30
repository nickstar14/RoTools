using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace RoTools.Services.Updates;

public enum UpdateStage
{
    Idle,
    Checking,
    UpToDate,
    Available,
    Downloading,
    Verifying,
    ReadyToInstall,
    Installing,
    Failed,
}

public sealed record UpdateCheck(UpdateStage Stage, ReleaseInfo? Release, string Message);

/// <summary>
/// End-to-end update flow against GitHub Releases: find, download, verify, hand off
/// to the platform installer.
///
/// Two rules keep this safe. RoTools never writes over its own running files - it
/// launches the platform's installer and exits - and it never runs a payload whose
/// SHA-256 does not match the release's published <c>SHA256SUMS.txt</c>.
/// </summary>
public sealed class UpdateManager
{
    private readonly LogService _log;

    public UpdateManager(LogService log)
    {
        _log = log;
        Client = new GitHubUpdateClient();
    }

    public GitHubUpdateClient Client { get; }

    public static string DownloadDirectory { get; } =
        Path.Combine(SettingsService.ConfigDirectory, "updates");

    public string ReleasesPageUrl => Client.ReleasesPageUrl;

    /// <summary>True when this build can install an update by itself.</summary>
    public static bool CanSelfInstall => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    // ── check ────────────────────────────────────────────────────────────
    public async Task<UpdateCheck> CheckAsync(string currentVersion, bool includePreRelease,
        CancellationToken token = default)
    {
        try
        {
            var release = await Client.FindLatestAsync(includePreRelease, token).ConfigureAwait(false);
            if (release is null)
                return new UpdateCheck(UpdateStage.UpToDate, null,
                    includePreRelease
                        ? "No releases published yet."
                        : "No stable release yet - turn on beta releases to see pre-releases.");

            if (SemVersion.Compare(release.Version, currentVersion) <= 0)
                return new UpdateCheck(UpdateStage.UpToDate, release,
                    $"You are on the latest version ({currentVersion}).");

            var kind = release.PreRelease ? "Beta" : "Version";
            return new UpdateCheck(UpdateStage.Available, release,
                $"{kind} {release.Version} is available.");
        }
        catch (HttpRequestException ex)
        {
            return new UpdateCheck(UpdateStage.Failed, null, $"Could not check for updates - {Describe(ex)}.");
        }
        catch (TaskCanceledException)
        {
            return new UpdateCheck(UpdateStage.Failed, null, "Could not check for updates - timed out.");
        }
        catch (Exception ex)
        {
            return new UpdateCheck(UpdateStage.Failed, null, $"Could not check for updates - {ex.Message}");
        }
    }

    private static string Describe(HttpRequestException ex) => ex.StatusCode switch
    {
        HttpStatusCode.NotFound => "the repository has no releases",
        HttpStatusCode.Forbidden => "GitHub's rate limit was reached, try later",
        null => "no connection",
        _ => $"GitHub replied {(int)ex.StatusCode}",
    };

    // ── download + verify ────────────────────────────────────────────────
    /// <summary>
    /// Downloads the payload for this platform and verifies it against the release's
    /// checksum file. Returns the path of the verified file.
    /// </summary>
    public async Task<string> DownloadAsync(ReleaseInfo release, IProgress<double> progress,
        CancellationToken token = default)
    {
        var asset = release.FindPayload()
            ?? throw new InvalidOperationException(
                "This release has no download for your platform. Install it from the release page.");

        var checksums = release.FindChecksums()
            ?? throw new InvalidOperationException(
                "This release has no SHA256SUMS.txt, so the download cannot be verified. " +
                "Install it from the release page instead.");

        Directory.CreateDirectory(DownloadDirectory);
        var target = Path.Combine(DownloadDirectory, asset.Name);
        var partial = target + ".part";
        if (File.Exists(partial)) File.Delete(partial);

        _log.Info($"Downloading {asset.Name} ({asset.Size / 1_048_576d:0.#} MB)...");

        using (var response = await GitHubUpdateClient
                   .GetStreamResponseAsync(asset.Url, token).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength ?? asset.Size;

            await using var source = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            await using var destination = File.Create(partial);

            var buffer = new byte[81920];
            long received = 0;
            int read;
            while ((read = await source.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, read), token).ConfigureAwait(false);
                received += read;
                if (total > 0) progress.Report(Math.Clamp(received / (double)total, 0, 1));
            }
        }

        var expected = await ReadExpectedHashAsync(checksums, asset.Name, token).ConfigureAwait(false);
        var actual = await ComputeSha256Async(partial, token).ConfigureAwait(false);
        if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(partial);
            _log.Error($"Checksum mismatch for {asset.Name}; the download was discarded.");
            throw new InvalidOperationException(
                "The download did not match the published checksum and was discarded.");
        }

        if (File.Exists(target)) File.Delete(target);
        File.Move(partial, target);
        _log.Info($"Downloaded and verified {asset.Name}.");
        return target;
    }

    private static async Task<string> ReadExpectedHashAsync(ReleaseAsset checksums, string fileName,
        CancellationToken token)
    {
        var text = await GitHubUpdateClient.GetStringAsync(checksums.Url, token).ConfigureAwait(false);
        foreach (var line in text.Split('\n'))
        {
            // "<64 hex>  <name>", the sha256sum format
            var trimmed = line.Trim();
            if (trimmed.Length < 66) continue;
            var hash = trimmed[..64];
            var name = trimmed[64..].TrimStart('*', ' ').Trim();
            if (name.Equals(fileName, StringComparison.OrdinalIgnoreCase)) return hash;
        }

        throw new InvalidOperationException($"{fileName} is not listed in SHA256SUMS.txt.");
    }

    private static async Task<string> ComputeSha256Async(string path, CancellationToken token)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false);
        return Convert.ToHexString(hash);
    }

    // ── install ──────────────────────────────────────────────────────────
    /// <summary>
    /// Starts the platform installer and reports whether the app should now quit.
    /// Windows runs the Inno Setup package silently; macOS hands a small script the
    /// job of swapping the bundle once this process has exited.
    /// </summary>
    public bool StartInstall(string payloadPath)
    {
        try
        {
            if (OperatingSystem.IsWindows()) return StartWindowsInstall(payloadPath);
            if (OperatingSystem.IsMacOS()) return StartMacInstall(payloadPath);
        }
        catch (Exception ex)
        {
            _log.Error($"Could not start the installer: {ex.Message}");
        }
        return false;
    }

    private bool StartWindowsInstall(string installerPath)
    {
        // /CLOSEAPPLICATIONS lets Restart Manager close this process if it is still
        // holding the old files; /RESTARTAPPLICATIONS brings RoTools back afterwards.
        var psi = new ProcessStartInfo(installerPath)
        {
            UseShellExecute = true,
            Arguments = "/SILENT /NORESTART /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS",
        };
        Process.Start(psi);
        _log.Info("Installer started; RoTools will close and reopen.");
        return true;
    }

    [SupportedOSPlatform("macos")]
    private bool StartMacInstall(string zipPath)
    {
        var bundle = LocateAppBundle();
        if (bundle is null)
        {
            _log.Warn("RoTools is not running from an .app bundle; opening the download instead.");
            Process.Start(new ProcessStartInfo(DownloadDirectory) { UseShellExecute = true });
            return false;
        }

        var script = Path.Combine(DownloadDirectory, "apply-update.sh");
        var staging = Path.Combine(DownloadDirectory, "staging");

        var sh = new StringBuilder();
        sh.Append("#!/bin/bash\n");
        sh.Append("set -e\n");
        sh.Append($"PID={Environment.ProcessId}\n");
        sh.Append($"APP=\"{bundle}\"\n");
        sh.Append($"ZIP=\"{zipPath}\"\n");
        sh.Append($"STAGE=\"{staging}\"\n");
        sh.Append("# wait for RoTools to exit before touching its bundle\n");
        sh.Append("for _ in $(seq 1 100); do kill -0 \"$PID\" 2>/dev/null || break; sleep 0.2; done\n");
        sh.Append("rm -rf \"$STAGE\"; mkdir -p \"$STAGE\"\n");
        sh.Append("ditto -x -k \"$ZIP\" \"$STAGE\"\n");
        sh.Append("rm -rf \"$APP\"\n");
        sh.Append("ditto \"$STAGE/RoTools.app\" \"$APP\"\n");
        sh.Append("xattr -cr \"$APP\" || true\n");
        sh.Append("rm -rf \"$STAGE\"\n");
        sh.Append("open \"$APP\"\n");
        File.WriteAllText(script, sh.ToString());
        File.SetUnixFileMode(script,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Process.Start(new ProcessStartInfo("/bin/bash", $"\"{script}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        });

        _log.Info("Update staged; RoTools will close and reopen.");
        return true;
    }

    /// <summary>Path of the .app this process is running from, if it is in one.</summary>
    private static string? LocateAppBundle()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 4 && directory is not null; i++, directory = directory.Parent)
        {
            if (directory.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                return directory.FullName;
        }
        return null;
    }

    public void OpenReleasesPage() => OpenUrl(ReleasesPageUrl);

    public void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            _log.Warn($"Could not open {url}: {ex.Message}");
        }
    }
}
