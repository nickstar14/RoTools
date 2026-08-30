# Review of RoTools v1 (Python / Tkinter)

The v1 source is preserved verbatim at [`archive/v1/RoTools.py`](../archive/v1/RoTools.py)
(1,162 lines, `VERSION = "1.2.0"`). Line references below point at that file.

This is why 2.0 is a rewrite rather than a patch.

---

## Summary

v1 worked on the machine it was written on. Its problems were not cosmetic bugs but
three structural choices — an absolute-pixel layout, a fake glass effect, and a
self-overwriting updater — that could not be fixed without replacing most of the
file. The UI collisions the user reported on Windows are a direct consequence of the
first of those.

---

## 1. The layout cannot survive a different font or a scaled display

**Severity: high — this is the reported bug.**

Every widget in v1 is positioned absolutely:

```python
W, H = 420, 620                          # line 320
...
sc = self._pane(pnl, PAD_X, 62, W - PAD_X*2, 130)
self._afk_cd_lbl.place(x=14, y=30)       # 30 pt countdown
tk.Label(sc, text="until next action").place(x=17, y=76)
self._afk_prog_cv, ... = self._prog(sc, 14, 94)
self._afk_stats_lbl.place(x=14, y=106)   # inside a 130 px card
```

Those offsets were measured against SF Pro on macOS. Three things break them on
Windows:

1. **Different font metrics.** Segoe UI is taller and wider than SF Pro at the same
   nominal size. The 30 pt countdown at `y=30` plus the label at `y=76` plus the
   stats line at `y=106` leaves ~15 px of room inside a 130 px card. Any extra line
   height pushes the stats text over the card's bottom edge and into the next card.
2. **DPI scaling.** Tk on Windows is DPI-unaware here. At 125% or 150% the process
   is either bitmap-stretched (blurry) or — once anything in the process turns
   awareness on — Tk scales its point-sized fonts while every `place(x=…, y=…)`
   coordinate stays in raw pixels. Text grows; the boxes do not move.
3. **No escape hatch.** `self.root.resizable(False, False)` (line 447) means the user
   cannot widen the window to compensate, and there is no scrolling anywhere.

2.0 uses layout containers exclusively — `Grid`, `StackPanel`, `DockPanel`,
`ScrollViewer` — and declares per-monitor-v2 DPI awareness in the app manifest. There
is not one absolute coordinate in the new UI.

## 2. `_resolve_font()` never returns a font

**Severity: high, and it makes #1 worse.**

```python
def _resolve_font():                     # line 307
    ...
    for f in (...candidates...):
        if f in avail: return            # line 314  <- returns None
    return "TkDefaultFont"
```

The success path returns `None` instead of `f`. Every `font=(self.F, 10)` in the app
therefore names no family at all, so Tk substitutes its own default. The carefully
chosen SF Pro / Segoe UI Variable stack never applies, and the metrics the pixel
offsets assume are never the metrics in use.

## 3. The glass effect is painted and then covered up

**Severity: medium (the whole visual premise).**

`_pane()` renders a translucent frosted PNG with Pillow, places it, and then puts an
**opaque** frame on top of it:

```python
tk.Label(parent, image=img, ...).place(x=x, y=y)          # frosted image
frm = tk.Frame(parent, bg=P["card_bg"], bd=0)             # opaque
frm.place(x=x+1, y=y+1, width=w-2, height=h-2)            # covers all but 1 px
```

Only a one-pixel rim of the frosted render is ever visible; the rest is flat fill.
Tk has no compositing, so this was the only way to get child widgets on top — which
is precisely why the toolkit was the wrong tool for the intended look. 2.0 gets real
window blur from the OS (Mica / acrylic / vibrancy) and composites translucent cards
over it.

## 4. The updater can destroy the installation

**Severity: high.**

```python
cur = Path(sys.executable if getattr(sys,'frozen',False) else os.path.abspath(__file__))
...
shutil.move(str(tmp), str(cur))          # lines 209, 221
```

`UPDATE_SCRIPT_URL` points at a `.py` file (line 62). In a PyInstaller build,
`sys.frozen` is true and `sys.executable` is `RoTools.exe` — so the updater downloads
Python source and moves it over the executable. The next launch runs a file that is
no longer a program.

It gets worse in combination: `VERSION` is `"1.2.0"` (line 48) while the repository's
`version.txt` says `2.0.0`, so the update check reports "update available" on every
launch and offers the user a one-click path to bricking their install.

2.0's updater only compares versions and links to the Releases page. It never writes
to its own install directory.

## 5. Tk objects are touched from worker threads

**Severity: medium — intermittent, hard to reproduce, real.**

`_afk_loop` runs on a background thread (line 765) and reads Tk variables directly:

```python
min_v = max(MIN_INTERVAL_MIN, int(self._afk_min_var.get()))   # line 771
```

Tcl/Tk is not thread-safe and expects all calls on the thread that created the
interpreter. Everywhere else the code is careful — `self._safe()` wraps UI updates in
`root.after(0, …)` — but the variable reads slipped through. Symptoms range from
nothing at all to a `RuntimeError: main thread is not in main loop` crash.

In 2.0 the engines never see a UI object: they publish plain fields and the view
models sample them on a dispatcher timer.

## 6. Rebuilding the UI leaks timers and can blank images

**Severity: low/medium.**

- `_build_afk()` schedules `self.root.after(1500, self._poll_roblox)` (line 712), and
  `_poll_roblox` reschedules itself forever (line 736). `_retheme()` calls
  `_build_panels()` again, so every theme switch starts an additional permanent
  polling chain.
- `_retheme()` calls `self._refs.clear()` (line 627) — dropping the only references
  to the `PhotoImage` objects the still-visible widgets are displaying — before the
  old panels are destroyed. Tk does not own those images; if the GC runs in that
  window, visible artwork blanks out.

## 7. Smaller things

- `_send_key` on Windows ignores the hold duration for `space` (`pydirectinput.press`)
  while honouring it for every other key, so "long hold" patterns are silently uneven.
- The canvas-drawn Start/Stop control has no hover, focus, keyboard activation, or
  accessibility surface; it is a rectangle bound to `<Button-1>`.
- Settings only persist when the user presses a "Save" label, which looks like static
  text.
- The repository's build scripts (`build-windows.bat`, `build-mac.sh`) referenced
  `roblox_afk_mover.py`, a file that does not exist in the repo — neither build
  script could have worked as committed.
- `README.md` described "Roblox AFK Mover v2.0" while the app called itself RoTools
  1.2.0.

---

## What carried over to 2.0

The parts worth keeping were the product decisions, not the code:

- The 18-minute interval ceiling and the reason for it.
- The non-repeating 2–7 key movement pattern with a 70/30 short/long hold split.
- Scan-code-level key injection on Windows and `kCGHIDEventTap` on macOS — v1 got the
  hard part right via `pydirectinput` and Quartz; 2.0 calls the same OS entry points
  directly.
- The F6 emergency stop.
- The glass aesthetic, this time rendered by the compositor rather than faked in Pillow.
