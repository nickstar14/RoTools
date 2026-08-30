<div align="center">

<img src="assets/logo-wordmark.png" alt="RoTools" width="420">

**A glass-styled Roblox toolkit for Windows and Apple Silicon.**

`2.0.0-beta.1` · .NET 10 + Avalonia · native `win-x64` and `osx-arm64` builds

</div>

---

## What it does

| Tool | What it is for |
|---|---|
| **AFK Mover** | Sends short, randomised bursts of movement keys every 1–18 minutes so Roblox never counts you as idle. |
| **Auto Clicker** | Clicks at a steady 1–25 per second, either indefinitely or for a set run length. |
| **Key Presser** *(new in 2.0)* | Presses one key an exact number of times across an exact window — *"X, 20 times, over 15 seconds."* |
| **Activity Log** | A live record of everything the tools did, mirrored to a daily file. |
| **About** | Version, theme, updates and the emergency-stop switch. |

The sidebar shows what every tool is doing from every page, so you always know what
is running. Everything stops instantly with **F6**, system-wide, even while Roblox
has focus.

<div align="center">

<img src="docs/images/key-presser-dark.png" alt="Key Presser page in dark mode" width="49%">
<img src="docs/images/afk-light.png" alt="AFK Mover page in light mode" width="49%">

</div>

---

## Install

Every release ships an installer and a portable build for both platforms:

| Platform | Installer | Portable |
|---|---|---|
| Windows 10/11 x64 | `RoTools-<version>-win-x64-setup.exe` | `RoTools-<version>-win-x64.exe` |
| macOS 11+ Apple Silicon | `RoTools-<version>-macos-arm64.dmg` | `RoTools-<version>-macos-arm64.zip` |

Grab them from [Releases](https://github.com/nickstar14/RoTools/releases).

### Windows 10/11 (x64)

1. Run `RoTools-<version>-win-x64-setup.exe`. It installs per-user into
   `%LOCALAPPDATA%\Programs\RoTools`, adds a Start-menu entry and an uninstaller,
   and never asks for admin rights.
2. SmartScreen will warn about an unknown publisher on first run (the build is not
   code-signed): **More info → Run anyway**.

Prefer no install? The portable `.exe` is a single self-contained file — just run it.

### macOS 11+ (Apple Silicon)

1. Open `RoTools-<version>-macos-arm64.dmg` and drag **RoTools** to Applications.
2. Clear the download quarantine flag:
   ```bash
   xattr -cr /Applications/RoTools.app
   ```
3. Grant input permission: **System Settings → Privacy & Security → Accessibility →** enable **RoTools**.
   Without it macOS silently swallows every synthetic keystroke.

> RoTools is a native arm64 binary. It does not run under Rosetta and there is no Intel build.

### Updating

RoTools updates itself from GitHub Releases. **About → Check now** finds the newest
release, downloads the installer for your platform, verifies it against the release's
published `SHA256SUMS.txt`, then hands over to the installer and restarts. It never
writes over its own running files, and it refuses to run a download whose checksum
does not match.

Beta builds are published as GitHub pre-releases; the **Include beta releases**
switch decides whether you are offered them.

---

## Using it

The [user guide](docs/user-guide.md) covers each tool in detail. The short version:

- **Key Presser** — pick a key, a count and a window. The page states the plan in
  plain English (*"X pressed 20 times over 15 seconds — one press every 750 ms
  (1.33 per second)"*) before you start, so the resulting rate is never a surprise.
  Add hold time, timing jitter, or loop the burst until you stop it.
- **AFK Mover** — set the minimum and maximum wait. Each cycle picks a random gap in
  that range and a random 2–7 key movement pattern that never repeats one of the last ten.
- **Auto Clicker** — the clicker uses the pointer where it already is, so park the
  cursor on the target first.

Settings save themselves as you change them, to `~/.rotools/settings.v2.json`.
Logs go to `~/.rotools/logs/`.

---

## Build it yourself

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). Full details in
[docs/building.md](docs/building.md).

```bash
# Windows  ->  dist/RoTools-<version>-win-x64.exe
pwsh build/build-windows.ps1
```

```bash
# macOS    ->  dist/RoTools.app, the .zip and (on macOS) the .dmg
./build/build-macos.sh
```

Both scripts publish self-contained single-file builds, so users need no .NET runtime.
The Windows script also builds the installer when Inno Setup is present.
Pushing a `v*` tag builds both platforms in CI and drafts a GitHub release
([.github/workflows/build.yml](.github/workflows/build.yml)).

---

## Repository layout

```
RoTools/
├─ src/RoTools/          Avalonia application (the 2.0 rewrite)
│  ├─ Models/            settings + the cross-platform key catalogue
│  ├─ Services/          input backends, engines, hotkeys, updates, logging
│  ├─ ViewModels/        one per page, plus the shared tool base class
│  ├─ Views/             XAML pages
│  └─ Styles/            design tokens and control styles
├─ assets/               generated logo, app icons (.ico/.icns)
├─ build/                per-platform build scripts and the Info.plist template
├─ installers/           Inno Setup script (Windows), macOS bundle inputs
├─ tools/                asset generation, .app bundler, checksum helper
├─ docs/                 guides, architecture, the v1 review
├─ archive/v1/           the retired Python app, kept verbatim
└─ RoTool uneditieds.png the master artwork — never modified
```

---

## Versioning

`2.0.0-beta.1` — SemVer 2.0.0 with a dotted pre-release tag. Beta builds increment
the pre-release counter (`-beta.2`, `-beta.3`), and dropping the tag ships the
stable release. Conventions are written down in [docs/versioning.md](docs/versioning.md);
the release history is in [CHANGELOG.md](CHANGELOG.md).

This is a beta: the Windows build has been exercised end to end, the macOS build
compiles and bundles but has not yet been run on hardware. Please file what you hit.

---

## Docs

| | |
|---|---|
| [User guide](docs/user-guide.md) | Every tool, setting and hotkey |
| [Building](docs/building.md) | Toolchain, publishing, CI, signing |
| [Architecture](docs/architecture.md) | How the app is put together |
| [v1 review](docs/v1-review.md) | What was wrong with the Python version and why 2.0 is a rewrite |
| [Versioning](docs/versioning.md) | Numbering and release conventions |

---

## Play fair

Automated input breaks the rules of some Roblox experiences. Use RoTools where it
is allowed, on your own machine and your own account. You are responsible for how
you use it.
