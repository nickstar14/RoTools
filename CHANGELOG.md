# Changelog

All notable changes to RoTools are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/); versioning follows
[SemVer 2.0.0](https://semver.org) as described in [docs/versioning.md](docs/versioning.md).

## [2.0.0-beta.1] - 2026-08-29

Complete rewrite. RoTools is now a .NET 10 / Avalonia application shipping as native
`win-x64` and `osx-arm64` builds. The Python version is archived unchanged at
`archive/v1/`.

### Added
- **Key Presser** — press one key an exact number of times across an exact window
  (*"X, 20 times, over 15 seconds"*), with hold time, timing jitter, burst looping
  and optional Roblox focus. The page states the resulting rate in plain English
  before you start.
- The RoTools logo in the app sidebar and About page, and as the Windows and macOS
  application icon, cut from the master artwork.
- Light / Dark / System theming that follows the OS live.
- An Activity Log page with severity colouring, tail-following and a daily log file.
- Roblox process/window detection with a live indicator.
- Middle and right mouse buttons for the Auto Clicker.
- Per-monitor-v2 DPI awareness on Windows.
- **Installers**: a per-user Inno Setup package for Windows (Start-menu entry,
  uninstaller, no UAC) and a drag-to-Applications `.dmg` for macOS. Portable builds
  are still published alongside them.
- **In-app updates from GitHub Releases** on both platforms: find, download with
  progress, verify against the release's `SHA256SUMS.txt`, install and restart.
  A beta-channel switch decides whether pre-releases are offered.
- A sidebar status panel showing what every tool is doing, from every page.
- Roblox detection now reports the evidence it matched on, and ignores leftover
  background processes that have no window.

### Changed
- **Every setting saves itself** as you change it. The v1 "Save" labels are gone.
- **Real glass.** The window asks the OS for Mica, acrylic or vibrancy and composites
  translucent cards over it, instead of Pillow-rendering a frosted image and covering
  it with an opaque frame.
- **Resizable, container-based layout.** No absolute pixel positioning anywhere, which
  is what caused the overlapping widgets on scaled Windows displays.
- The action button is pinned to the bottom of each page and can never scroll away.
- Timing is anchored to the start of a run rather than accumulated per action, so
  rates stay honest — including a spin-wait for the last few milliseconds, which the
  ~15 ms Windows timer granularity would otherwise ruin.
- Auto Clicker now reaches 25 cps (was 20).
- Settings moved to `~/.rotools/settings.v2.json`; logs moved to `~/.rotools/logs/`.
  v1's `settings.json` is left untouched.
- The emergency stop is now reported when it cannot be registered, rather than
  failing silently.

### Fixed
- The updater no longer overwrites the running program. It hands off to the platform
  installer and exits; v1 could download Python source over a packaged `.exe`
  ([details](docs/v1-review.md#4-the-updater-can-destroy-the-installation)).
- The font stack is actually applied — v1's font resolver returned `None` on success.
- No Tk-style cross-thread UI access: engines publish plain state and the UI samples it.
- Theme switching no longer leaks a Roblox-polling timer per switch, or drop image
  references while they are still on screen.
- Key hold duration is honoured for every key, Space included.

### Removed
- The Python/Tkinter implementation and its PyInstaller build scripts (archived).
- Self-overwriting updates. See above.

### Known issues
- The macOS build compiles, bundles and is a verified arm64 Mach-O, but has not yet
  been run on Apple hardware. The global hotkey (CGEventTap) and Roblox focusing
  (AppleScript) are the parts most likely to need adjustment.
- Neither build is code-signed, so both platforms warn on first launch.

---

> The 1.x entries below are reconstructed from the patch notes embedded in
> `archive/v1/RoTools.py`. Their dates come from file timestamps and are approximate.

## [1.2.0] - 2026-04-05

### Added
- Light / dark / system theme selection.
- Floating rounded navigation bar.
- Single toggle Start/Stop button.
- F6 global emergency stop.

### Fixed
- Vertical spacing throughout.

## [1.1.0] - 2026-03-30

### Added
- Auto Clicker with configurable speed and duration.

### Changed
- AFK settings merged inline.

## [1.0.0] - 2026-02-28

Initial release. macOS ARM64 and Windows x64, Python + Tkinter.

[2.0.0-beta.1]: https://github.com/nickstar14/RoTools/releases/tag/v2.0.0-beta.1
