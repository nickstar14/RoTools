# Architecture

RoTools 2.0 is a .NET 10 / Avalonia 11 desktop app. One codebase, two native
targets: `win-x64` and `osx-arm64`.

---

## Why Avalonia

The rewrite needed a UI toolkit that is genuinely cross-platform, DPI-correct, and
capable of real window materials. The shortlist:

| Option | Verdict |
|---|---|
| **WPF** | Windows only. Out. |
| **.NET MAUI** | macOS support goes through Mac Catalyst and needs a Mac with Xcode for every build. Heavy for a five-page utility. |
| **Avalonia 11** | Runs natively on both targets, cross-publishes from any host, does Mica/acrylic on Windows and vibrancy on macOS, and uses a real layout system. Chosen. |

Avalonia also cross-publishes: the macOS arm64 binary in `dist/` was produced on
Windows. Only ad-hoc signing needs an actual Mac.

---

## Layers

```
Views (XAML)            what it looks like
   |  binding
ViewModels              what it says, and when
   |  plain properties + a 5 Hz sample timer
Services / Engines      what it does, on background threads
   |  IInputBackend
Platform backends       SendInput (Windows) / Quartz (macOS)
```

Nothing below the view models knows Avalonia exists, apart from `LogService`, which
marshals to the UI thread so the log collection can be bound directly.

### Threading

Automation runs on background tasks; the UI never blocks. Rather than marshalling
every counter change, each engine publishes plain properties from its worker and
each tool view model samples them on a 200 ms `DispatcherTimer`. One timer, one
thread boundary, no cross-thread property change events.

This is the direct answer to v1, which read Tk variables from worker threads —
undefined behaviour in Tk and a genuine crash risk.

---

## Services

| Type | Responsibility |
|---|---|
| `IInputBackend` | Key presses, clicks, Roblox detection and focus, permission probe. |
| `WindowsInputBackend` | `SendInput` with **scan codes**. Roblox reads DirectInput/Raw Input, which ignores synthetic virtual-key events — scan codes are what make injected keys register in-game. Scan codes come from `MapVirtualKey` at runtime, so no hardcoded table. |
| `MacInputBackend` | Quartz Event Services posted to `kCGHIDEventTap`, plus `AXIsProcessTrusted` for the permission check and `osascript` to raise the Roblox window. |
| `NullInputBackend` | Keeps the UI usable on unsupported platforms instead of failing to start. |
| `IHotkeyService` | Windows: `RegisterHotKey` with a null window and a private message pump. macOS: a listen-only `CGEventTap` on its own `CFRunLoop`. Both report *why* they could not arm rather than failing silently. |
| `SettingsService` | JSON at `~/.rotools/settings.v2.json`, debounced 800 ms, written via a temp file and atomic move. |
| `LogService` | Bounded in-memory collection for the UI plus a daily append-only file. |
| `GitHubUpdateClient` | Reads the repository's releases from the GitHub API, filters drafts and (optionally) pre-releases, and picks the highest **SemVer** rather than the most recent, so a late hotfix on an old branch cannot pull users backwards. |
| `UpdateManager` | Downloads the platform's payload with progress, verifies its SHA-256 against the release's `SHA256SUMS.txt`, and hands off to the platform installer. Never writes to its own install directory. |
| `SemVersion` | Ordering that understands pre-releases: `2.0.0-beta.1 < 2.0.0-beta.2 < 2.0.0`. |

### Engines

`AutomationEngine` owns the Start/Stop lifecycle, the cancellation token, status and
progress. Three subclasses implement `RunAsync`:

- **`AfkEngine`** — random interval, random non-repeating key pattern.
- **`ClickerEngine`** — fixed rate, optional run length.
- **`KeyPresserEngine`** — count over a window, with hold, jitter and loop.

Both timed engines schedule against an **anchored** deadline (`n × interval` from the
start of the run) rather than sleeping `interval` after each action, so latency does
not accumulate. `DelayUntilAsync` waits with `Task.Delay` down to the last ~12 ms and
then spins, because a 15 ms OS timer granularity would otherwise cap the clicker
around 60 cps and make 20 cps visibly wrong.

---

### Updating

The update path is deliberately boring, because it is the one part of the app that
runs downloaded code:

1. `GET /repos/{owner}/{repo}/releases`, pick the best release.
2. Download `*-win-x64-setup.exe` (Windows) or `*-macos-arm64.zip` (macOS).
3. Fetch `SHA256SUMS.txt` from the same release and compare hashes. A mismatch, or a
   missing checksum file, aborts the update.
4. Windows: run the Inno Setup package with `/SILENT /CLOSEAPPLICATIONS
   /RESTARTAPPLICATIONS` — a per-user install, so no UAC prompt. macOS: write a short
   script that waits for this process to exit, `ditto`s the new bundle over the old
   one, clears quarantine and reopens the app.
5. Quit, and let the installer do the rest.

The app never replaces its own running files: Windows would refuse anyway, and on
macOS it would invalidate the bundle's signature.

## UI

### Layout

Everything is a layout container — `Grid`, `StackPanel`, `DockPanel`, `ScrollViewer`.
There is not a single absolute coordinate in the app. That is deliberate: v1 placed
every widget at a hardcoded pixel offset computed for macOS font metrics, which is
exactly why it collided on Windows. See [the v1 review](v1-review.md).

Each tool page is a two-row grid: a scrolling content column and a pinned action
button. Content has a `MaxWidth` so lines stay readable when the window is wide.

### Glass

Three layers stacked in a `Panel`:

1. `ExperimentalAcrylicBorder` — the window material itself. The window requests
   `Mica → AcrylicBlur → Blur → None` and Avalonia takes the best the OS offers
   (Mica on Windows 11, vibrancy on macOS, a flat tint anywhere else).
2. Three large radial-gradient ellipses in the brand's red, gold and blue, anchored
   to window corners so they follow a resize.
3. The chrome: a translucent sidebar and cards at 6% white (dark) / 72% white (light)
   with hairline borders and a soft shadow.

The client area is extended under the system decorations
(`ExtendClientAreaToDecorationsHint`), so the glass runs edge to edge while the OS
still draws its own caption buttons and traffic lights.

### Theming

`Styles/Theme.axaml` holds every colour as a token inside
`ResourceDictionary.ThemeDictionaries`, one entry per variant. Switching theme sets
`Application.RequestedThemeVariant` — no rebuilding of the visual tree, no code that
knows which theme is active. `Styles/Controls.axaml` maps those tokens onto control
styles (`card`, `pill`, `primary`, `nav`, typography classes).

---

## Assets

`tools/make_assets.py` regenerates everything from `RoTool uneditieds.png`, which is
never modified. It flood-fills the grey background away by walking only across flat
pixel transitions — so the fill follows the background gradient into every corner but
stops dead at the artwork's hard black outline — then splits the emblem from the
wordmark at the thinnest column between them.

Outputs: `logo-wordmark.png` (sidebar), `logo-icon.png` (About page, window icon),
`icon.ico` (Windows, 7 sizes), `icon.icns` (macOS, 8 sizes — written directly, since
Pillow only saves ICNS on macOS).
