# Roblox AFK Mover v2.0

Glassmorphic cross-platform AFK tool.  
Runs **native ARM64 on Apple Silicon** and **x64 on Windows**.  
Single `.py` source file — one codebase for both platforms.

---

## Quick Start

### macOS
```bash
pip install -r requirements-mac.txt
python3 roblox_afk_mover.py
```
Grant **Accessibility** permission when prompted:  
System Settings → Privacy & Security → Accessibility → ＋ → add the app

### Windows
```bash
pip install -r requirements-windows.txt
python roblox_afk_mover.py
```

---

## Build a standalone app

### macOS  (ARM64 native .app)
```bash
chmod +x build-mac.sh && ./build-mac.sh
# → dist/Roblox AFK Mover.app
```
First launch: right-click → Open → Open (unsigned app bypass)

### Windows (.exe)
```
build-windows.bat
# → dist/Roblox_AFK_Mover.exe
```

---

## Auto-updater setup

1. Push your repo to GitHub
2. Edit the two URLs at the top of `roblox_afk_mover.py`:
   ```python
   UPDATE_VERSION_URL = "https://raw.githubusercontent.com/YOU/REPO/main/version.txt"
   UPDATE_SCRIPT_URL  = "https://raw.githubusercontent.com/YOU/REPO/main/roblox_afk_mover.py"
   ```
3. When you release a new version:
   - Bump `VERSION = "2.1.0"` in the `.py`
   - Update `version.txt` to match
   - Push both files
4. The app checks on every launch and shows an update banner if a newer version is found

---

## How it works

| Feature | Detail |
|---|---|
| Key injection (Mac) | `Quartz.CGEventPost` — same API as native Swift, no Rosetta |
| Key injection (Win) | `pydirectinput.SendInput` — DirectInput compatible with games |
| Roblox focus | `NSWorkspace` (Mac) / `pygetwindow` (Win) bring Roblox to front before input |
| Max interval | Capped at **18 minutes** — Roblox disconnects after ~20 min idle |
| Pattern variety | 2–7 keys per action, 70% short press (0.1–0.5s) / 30% long (0.5–1.8s), dedup history of last 10 |
| Settings | Saved to `~/.robloxafkmover/settings.json` |
| Logs | Written to `~/.robloxafkmover/log_YYYY-MM-DD.txt` |
| UI | Glassmorphic — PIL mesh gradient bg + frosted card overlay, animated status |
| Windows 11 | Attempts DWM Mica blur effect automatically |

---

## Dependencies

| Package | Mac | Win | Purpose |
|---|---|---|---|
| `pillow` | ✅ | ✅ | Glass background rendering |
| `customtkinter` | ✅ | ✅ | Modern button widgets |
| `requests` | ✅ | ✅ | Auto-updater |
| `packaging` | ✅ | ✅ | Version comparison |
| `pyobjc-framework-Quartz` | ✅ | — | Key injection |
| `pyobjc-framework-AppKit` | ✅ | — | Window focus |
| `pydirectinput` | — | ✅ | Key injection |
| `pygetwindow` | — | ✅ | Window focus |
