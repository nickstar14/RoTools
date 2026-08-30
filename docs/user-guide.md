# RoTools user guide

Covers version `2.0.0-beta.1`.

---

## The window

RoTools is one window with a sidebar. The sidebar carries the five pages, a status
panel, and a **Stop everything** button.

The status panel lists all three tools on every page, so what is running never
depends on which page you happen to be on:

```
- 1 running
  AFK Mover        Idle
  Auto Clicker     Idle
  Key Presser      7 / 20
```

A running tool is shown in full contrast with its live number - the countdown to the
next AFK move, the clicker's running total, or the key presser's position in the
current burst. Idle tools stay dimmed.

The window is resizable. Content scrolls; the Start/Stop button never does — it
stays pinned to the bottom of the page.

---

## Emergency stop

**F6 stops every tool immediately**, system-wide, even while Roblox has focus.

- The same key works as an in-window shortcut, and the sidebar button does the same thing.
- Turn the global hotkey off under **About → Emergency stop** if F6 clashes with something.
- On Windows the hotkey fails to register if another app already owns F6 — the About
  page says so rather than pretending it worked.
- On macOS it needs the Accessibility permission, same as key injection.

---

## AFK Mover

Keeps a session alive by periodically sending a short burst of movement keys.

| Setting | Meaning |
|---|---|
| **Minimum wait** / **Maximum wait** | Each cycle waits a random number of minutes in this range. |
| **Bring Roblox to the front before moving** | Focuses the Roblox window first, so the keys land in the game and not in whatever you are doing. |
| **Skip the move when Roblox is not running** | Does nothing (and logs it) instead of typing into another app. |

The card also states *why* it thinks Roblox is or is not running - "Matched a visible
window titled Roblox", for instance. See [Roblox detection](#roblox-detection) if that
disagrees with what you see on screen.

**Capped at 18 minutes.** Roblox disconnects after roughly 20 minutes of inactivity,
so a longer gap would defeat the point.

Each action is 2–7 keys drawn from `W A S D Space`, 70% short taps (100–500 ms) and
30% longer holds (500–1800 ms), and never repeats one of the last ten patterns. The
card shows the countdown to the next action, how many moves this session, and whether
Roblox is currently detected.

---

## Auto Clicker

| Setting | Meaning |
|---|---|
| **Clicks per second** | 1–25. The card shows the resulting gap in milliseconds. |
| **Run length** | Minutes, or `0` for "until you stop it". |
| **Button** | Left, right or middle. |

The clicker clicks wherever the pointer already is — it never moves the cursor. Park
it on the target before starting.

Timing is anchored to the start of the run: click *n* is due at *n × interval*, so one
slow click does not push every later one back.

---

## Key Presser

The 2.0 headline feature: press one key an exact number of times across an exact
window.

![Key Presser running](images/key-presser-running.png)

### The three inputs

| Input | Example |
|---|---|
| **Key** | `X` — letters, digits, arrows, F1–F12, Space/Enter/Tab/Esc, modifiers |
| **Times** | `20` |
| **Over (seconds)** | `15` |

The page restates it as a sentence before you start:

> X pressed 20 times over 15 seconds — one press every 750 ms (1.33 per second).

The interval is simply `seconds ÷ times`. The first press goes out immediately, the
last at `(times − 1) × interval`, and the burst is considered complete at the full
window — so a looped burst keeps exactly the rate you asked for instead of creeping
faster every repetition.

### Fine tuning

| Setting | Meaning |
|---|---|
| **Hold each press** | How long the key is held down, 0–300 ms. Automatically clamped to 60% of the interval so presses cannot overlap. |
| **Timing jitter** | Shifts individual presses off the grid by up to ±*n*% of the interval. The grid itself does not move, so the total window is unchanged. |
| **Repeat the burst until stopped** | Runs the same burst over and over. |
| **Focus Roblox before each burst** | Brings the game forward first. Leave it off to press into whatever is focused. |

### Where the keys land

RoTools sends system-level input, not app-targeted input: presses go to whatever
window has focus at that moment. Either enable *Focus Roblox before each burst*, or
click into the target yourself before starting.

---

## Activity Log

A live feed of what the tools did, colour-coded by kind: actions in green, info in
blue, warnings in amber, errors in red. It follows the tail automatically.

- **Clear** empties the on-screen list (the file keeps everything).
- **Open folder** opens `~/.rotools/logs/`, where each day gets its own
  `rotools-YYYY-MM-DD.log`.

---

## About

- **Version** — the running version, platform, architecture and input backend.
  A `BETA` badge appears whenever the version carries a pre-release tag.
- **Appearance** — Light, Dark, or System. System follows the OS and changes with it.
- **Emergency stop** — enable or disable the global F6 hotkey.

### Updates

RoTools updates itself from this project's GitHub releases.

1. **Check now** asks GitHub for the newest release and compares versions properly,
   so `2.0.0-beta.2` counts as newer than `2.0.0-beta.1` but older than `2.0.0`.
2. **Download and install** fetches the installer for your platform, with progress.
3. The download is checked against the `SHA256SUMS.txt` published with that release.
   A mismatch is discarded and reported - RoTools will not run an unverified file.
4. RoTools stops every tool, hands over to the installer and closes. Windows reopens
   it after the silent install; macOS swaps the app bundle and relaunches it.

| Switch | Effect |
|---|---|
| **Check for updates when RoTools starts** | Runs step 1 in the background at launch. |
| **Include beta releases** | Offers GitHub pre-releases. On by default while 2.0 is itself a beta - turn it off to follow stable releases only. |

RoTools never overwrites its own running files. v1 did exactly that, and could replace
a packaged `.exe` with Python source
([details](v1-review.md#4-the-updater-can-destroy-the-installation)).

**Open releases** takes you to the same downloads in a browser; verified downloads are
kept in `~/.rotools/updates/`.

---

## Roblox detection

The AFK Mover shows whether Roblox is running, and says what it matched on:

| Evidence | Meaning |
|---|---|
| *Matched a visible window titled "Roblox"* | A real Roblox window exists. This is the signal the AFK Mover acts on. |
| *Matched RobloxPlayerBeta (PID nnnn)* | The process has a window, though it may be minimised. |
| *... is running with no window - probably a leftover process* | Roblox crashed or closed badly and left a process behind. RoTools does **not** count this as running. |
| *No Roblox window or process found* | Nothing found. |

If it says Roblox is running when you think you closed it, open Task Manager (macOS:
Activity Monitor) and look for `RobloxPlayerBeta`. A lingering Roblox process that
still owns a window is genuinely there; ending it changes what RoTools reports.

---

## Where your data lives

| Path | What |
|---|---|
| `~/.rotools/settings.v2.json` | Every setting, saved a moment after you change it |
| `~/.rotools/logs/rotools-<date>.log` | Daily activity log |
| `~/.rotools/settings.json` | **v1's** settings. RoTools 2.0 never reads or writes it. |

On Windows `~` is `C:\Users\<you>`.

---

## Troubleshooting

**Nothing happens in Roblox, but the counter goes up.**
The keys are going somewhere else. Turn on *Focus Roblox* for the tool you are using,
or click into the game before starting.

**macOS: nothing happens anywhere.**
Accessibility permission is missing or was granted to an older copy of the app. Remove
RoTools from **System Settings → Privacy & Security → Accessibility**, add it again,
and restart it. The About page reports the permission state.

**macOS: "RoTools is damaged and can't be opened".**
That is the quarantine flag on an unsigned download, not actual damage:
`xattr -cr /Applications/RoTools.app`.

**Windows: F6 does not stop anything.**
Another app registered F6 first. The About page shows the reason; use the sidebar
button, or free up the key.

**The update check says it cannot reach GitHub.**
Harmless — it only affects the update notice. Check
[the releases page](https://github.com/nickstar14/RoTools/releases) directly.

**An update refuses to install: "did not match the published checksum".**
Working as intended - the download was corrupted or tampered with, and was deleted.
Try again; if it persists, install from the releases page by hand.

**"This release has no SHA256SUMS.txt".**
That release was published without its checksum file, so RoTools cannot verify the
download. Install it manually.
