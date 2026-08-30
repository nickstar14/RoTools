# Building RoTools

## Prerequisites

| | |
|---|---|
| **.NET SDK 10.0** | [download](https://dotnet.microsoft.com/download/dotnet/10.0). `dotnet --list-sdks` should show a `10.0.x`. |
| **Python 3.9+** | Only for the asset generator and the macOS `.app` bundler. Not needed to compile. |
| **PowerShell 7** | Only for `build/build-windows.ps1`. Windows PowerShell 5.1 also works. |
| **Inno Setup 6** | Only for the Windows installer. [Download](https://jrsoftware.org/isdl.php); a per-user install (`/CURRENTUSER`) is enough. Skip it with `-NoInstaller`. |

No IDE required. There is one project: `src/RoTools/RoTools.csproj`.

```bash
dotnet run --project src/RoTools        # debug run
dotnet build src/RoTools                # compile only
```

---

## Release builds

Both scripts read the version from `version.txt` and write to `dist/`.

### Windows x64

```powershell
pwsh build/build-windows.ps1
```

Produces two files:

| File | What |
|---|---|
| `dist/RoTools-<version>-win-x64.exe` | Portable, self-contained, single file (~47 MB) |
| `dist/RoTools-<version>-win-x64-setup.exe` | Inno Setup installer (~42 MB) |

The installer is per-user (`PrivilegesRequired=lowest`), so it never triggers UAC —
which is what lets the in-app updater run it silently with
`/SILENT /CLOSEAPPLICATIONS /RESTARTAPPLICATIONS`. Pass `-NoInstaller` to skip it.

### macOS arm64

```bash
./build/build-macos.sh
```

Produces:

| File | What |
|---|---|
| `dist/RoTools.app` | The bundle itself |
| `dist/RoTools-<version>-macos-arm64.zip` | Portable, and what the in-app updater downloads |
| `dist/RoTools-<version>-macos-arm64.dmg` | Drag-to-Applications installer (macOS hosts only — it needs `hdiutil`) |

Run it **on macOS** for a locally signed bundle. It also runs on Windows or Linux via
bash as a cross-build — Avalonia and .NET both cross-publish cleanly — and
`tools/pack_macos_app.py` sets the executable bit inside the zip so the bundle still
launches. The only thing a cross-build cannot do is sign.

### What the publish flags mean

```
-r win-x64 / osx-arm64                     target runtime, no host-portable build
--self-contained true                      bundle the runtime
-p:PublishSingleFile=true                  one file the user can just run
-p:IncludeNativeLibrariesForSelfExtract    Avalonia's Skia natives go inside it too
-p:EnableCompressionInSingleFile=true      roughly halves the download
-p:DebugType=none                          no .pdb next to the binary
```

Trimming is deliberately **off**: Avalonia resolves XAML types reflectively and a
trimmed build is a class of startup crash that only shows up in release.

---

## Signing and first launch

Neither build is code-signed, so both platforms warn on first run.

**Windows** — SmartScreen shows "unknown publisher". A signed build needs an
Authenticode certificate and `signtool sign /fd SHA256 /tr <timestamp-url> dist\*.exe`.

**macOS** — `build-macos.sh` applies an ad-hoc signature (`codesign --sign -`) when
run on a Mac, which is enough for the app to launch locally but not to pass Gatekeeper
on someone else's machine. Users clear quarantine with:

```bash
xattr -cr /Applications/RoTools.app
```

Proper distribution needs an Apple Developer ID, `codesign --options runtime`, and
`notarytool submit --wait`. The workflow has the hooks in the right place if you get
a certificate.

---

## Continuous integration

[`.github/workflows/build.yml`](../.github/workflows/build.yml) builds both platforms
on every push to `main` or `beta`, and on every PR:

- `windows-latest` runs the PowerShell script and uploads the `.exe`.
- `macos-14` (Apple Silicon) runs the shell script and uploads the signed `.zip`.
- Pushing a `v*` tag adds a release job that drafts a GitHub release with both
  artifacts attached. A tag containing a hyphen — `v2.0.0-beta.1` — is marked as a
  **pre-release** automatically.

The release job also writes **`SHA256SUMS.txt`** over every artifact and attaches it.
That is not optional: the in-app updater refuses to install a download not listed
there. Building a release by hand? Run `python tools/checksums.py` over `dist/` and
upload its output too.

Asset names matter — the updater looks for files ending in `-win-x64-setup.exe` or
`-macos-arm64.zip`, plus `SHA256SUMS.txt`. Keep the names the build scripts produce.

Release checklist:

1. Update `version.txt` and `<Version>` / `<InformationalVersion>` in the `.csproj`.
   `<Version>` stays numeric; `<InformationalVersion>` carries the pre-release tag.
2. Add the entry to `CHANGELOG.md`.
3. Commit, tag `vX.Y.Z[-tag.N]`, push the tag.
4. Review the drafted release and publish it — the updater only sees published,
   non-draft releases.

---

## Regenerating the artwork

```bash
python tools/make_assets.py
```

Reads `RoTool uneditieds.png` (never modified) and rewrites `assets/` plus the copies
under `src/RoTools/Assets/`. Requires `pillow` and `numpy`. Run it only if the master
artwork changes — the outputs are committed.

---

## Project conventions

- Target framework `net10.0`, nullable enabled, implicit usings on.
- Views are XAML with a code-behind that does nothing but `InitializeComponent` —
  the only exceptions are the window drag strip and the log's auto-scroll.
- No MVVM framework. `ViewModelBase` is 20 lines and `RelayCommand` is 25; a
  source-generator dependency would not pay for itself here.
- P/Invoke declarations live at the bottom of the class that uses them, private.
- Every `catch` either logs or carries a comment saying why swallowing is correct.
