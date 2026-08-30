"""
RoTools v1.2.0  —  Cross-platform Roblox toolkit
macOS ARM64 + Windows x64

Install (macOS):   pip install pillow requests packaging pynput pyobjc-framework-Quartz pyobjc-framework-AppKit
Install (Windows): pip install pillow requests packaging pynput pydirectinput pygetwindow

Build (macOS):   pyinstaller --onefile --windowed --target-arch arm64 --name "RoTools" rotools.py
Build (Windows): pyinstaller --onefile --windowed --name "RoTools" rotools.py
"""

# ─────────────────────────────────────────────────────────────────
#  IMPORTS
# ─────────────────────────────────────────────────────────────────
import os, sys, json, math, random, time, logging, platform, threading, subprocess
from datetime import datetime
from pathlib import Path

import tkinter as tk
from tkinter import ttk, messagebox, font as tkfont

try:
    from PIL import Image, ImageDraw, ImageFilter, ImageTk
    HAS_PIL = True
except ImportError:
    HAS_PIL = False

try:
    import requests; HAS_REQUESTS = True
except ImportError:
    HAS_REQUESTS = False

try:
    from packaging import version as pkg_version; HAS_PACKAGING = True
except ImportError:
    HAS_PACKAGING = False

try:
    from pynput import mouse as pynput_mouse, keyboard as pynput_keyboard
    HAS_PYNPUT = True
except ImportError:
    HAS_PYNPUT = False

# ─────────────────────────────────────────────────────────────────
#  APP METADATA
# ─────────────────────────────────────────────────────────────────
APP_NAME    = "RoTools"
VERSION     = "1.2.0"
PATCH_NOTES = (
    "v1.2.0\n"
    "Light / dark / system theme. Floating rounded nav bar.\n"
    "Single toggle Start/Stop button. F6 global emergency stop.\n"
    "Fixed all vertical spacing.\n\n"
    "v1.1.0\n"
    "Auto Clicker with configurable speed and duration.\n"
    "Merged AFK settings inline.\n\n"
    "v1.0.0\n"
    "Initial release. ARM64 macOS + Windows x64.\n"
)

UPDATE_VERSION_URL = "https://raw.githubusercontent.com/nickstar14/Roblox-AFK-Mover/master/version.txt"
UPDATE_SCRIPT_URL  = "https://raw.githubusercontent.com/nickstar14/Roblox-AFK-Mover/master/rotools.py"

MAX_INTERVAL_MIN, MIN_INTERVAL_MIN = 18, 1

# ─────────────────────────────────────────────────────────────────
#  PLATFORM
# ─────────────────────────────────────────────────────────────────
PLAT   = platform.system()
IS_MAC = PLAT == "Darwin"
IS_WIN = PLAT == "Windows"
ARCH   = platform.machine()

# ─────────────────────────────────────────────────────────────────
#  KEY INJECTION
# ─────────────────────────────────────────────────────────────────
if IS_MAC:
    try:
        from Quartz import (CGEventCreateKeyboardEvent, CGEventPost,
                            kCGHIDEventTap, CGEventSourceCreate,
                            kCGEventSourceStateHIDSystemState)
        import AppKit
        _KC = {'w': 13, 'a': 0, 's': 1, 'd': 2, 'space': 49}

        def _focus_roblox():
            for a in AppKit.NSWorkspace.sharedWorkspace().runningApplications():
                if a.localizedName() and 'roblox' in a.localizedName().lower():
                    a.activateWithOptions_(AppKit.NSApplicationActivateIgnoringOtherApps)
                    time.sleep(0.25); return True
            return False

        def _roblox_running():
            return any(a.localizedName() and 'roblox' in a.localizedName().lower()
                       for a in AppKit.NSWorkspace.sharedWorkspace().runningApplications())

        def _send_key(key, hold):
            src = CGEventSourceCreate(kCGEventSourceStateHIDSystemState)
            CGEventPost(kCGHIDEventTap, CGEventCreateKeyboardEvent(src, _KC.get(key, 49), True))
            time.sleep(hold)
            CGEventPost(kCGHIDEventTap, CGEventCreateKeyboardEvent(src, _KC.get(key, 49), False))

        BACKEND = f"Quartz · {ARCH}"
    except ImportError:
        raise SystemExit("macOS: pip install pyobjc-framework-Quartz pyobjc-framework-AppKit")

elif IS_WIN:
    try:
        import pydirectinput
        pydirectinput.FAILSAFE = False; pydirectinput.PAUSE = 0.02
        try:
            import pygetwindow as gw
            def _focus_roblox():
                wins = gw.getWindowsWithTitle("Roblox")
                if not wins: return False
                try:
                    if not wins[0].isActive: wins[0].activate(); time.sleep(0.3)
                except Exception: pass
                return True
            def _roblox_running(): return bool(gw.getWindowsWithTitle("Roblox"))
        except ImportError:
            def _focus_roblox(): return True
            def _roblox_running(): return True

        def _send_key(key, hold):
            if key == 'space': pydirectinput.press('space')
            else: pydirectinput.keyDown(key); time.sleep(hold); pydirectinput.keyUp(key)

        BACKEND = f"DirectInput · {ARCH}"
    except ImportError:
        raise SystemExit("Windows: pip install pydirectinput pygetwindow")
else:
    raise SystemExit(f"Unsupported: {PLAT}")

# ─────────────────────────────────────────────────────────────────
#  MOUSE CLICK
# ─────────────────────────────────────────────────────────────────
if HAS_PYNPUT:
    _mc = pynput_mouse.Controller()
    def _do_click():
        _mc.press(pynput_mouse.Button.left)
        time.sleep(0.008)
        _mc.release(pynput_mouse.Button.left)
elif IS_WIN:
    import ctypes as _ct
    def _do_click():
        _ct.windll.user32.mouse_event(2, 0, 0, 0, 0)
        time.sleep(0.008)
        _ct.windll.user32.mouse_event(4, 0, 0, 0, 0)
else:
    def _do_click(): pass

# ─────────────────────────────────────────────────────────────────
#  PATHS & SETTINGS
# ─────────────────────────────────────────────────────────────────
CONFIG_DIR    = Path.home() / ".rotools"
CONFIG_DIR.mkdir(parents=True, exist_ok=True)
SETTINGS_FILE = CONFIG_DIR / "settings.json"
LOG_FILE      = CONFIG_DIR / f"log_{datetime.now().strftime('%Y-%m-%d')}.txt"

logging.basicConfig(filename=str(LOG_FILE), level=logging.INFO,
                    format='[%(asctime)s] %(message)s', datefmt='%H:%M:%S')

_DEFAULTS = {"min_interval": 2, "max_interval": 7,
             "clicker_cps": 5, "clicker_duration": 0, "theme": "system"}

def load_settings():
    try:
        with open(SETTINGS_FILE) as f: return {**_DEFAULTS, **json.load(f)}
    except Exception: return dict(_DEFAULTS)

def save_settings(s):
    try:
        with open(SETTINGS_FILE, 'w') as f: json.dump(s, f, indent=2)
    except Exception: pass

# ─────────────────────────────────────────────────────────────────
#  AFK PATTERN
# ─────────────────────────────────────────────────────────────────
KEYS = ['w', 'a', 's', 'd', 'space']; _recent = []

def _unique_pattern():
    def gen():
        return [(random.choice(KEYS),
                 random.uniform(0.1, 0.5) if random.random() < 0.7
                 else random.uniform(0.5, 1.8))
                for _ in range(random.randint(2, 7))]
    p = gen()
    while p in _recent: p = gen()
    _recent.append(p)
    if len(_recent) > 10: _recent.pop(0)
    return p

# ─────────────────────────────────────────────────────────────────
#  UPDATER
# ─────────────────────────────────────────────────────────────────
def check_update(cb):
    if not HAS_REQUESTS or not HAS_PACKAGING: cb(None); return
    try:
        r = requests.get(UPDATE_VERSION_URL, timeout=6); r.raise_for_status()
        remote = r.text.strip()
        cb(remote if pkg_version.parse(remote) > pkg_version.parse(VERSION) else None)
    except Exception: cb(None)

def do_update(new_ver, pcb, dcb):
    if not HAS_REQUESTS: dcb(False, "requests not installed"); return
    try:
        pcb(0.05, "Connecting…")
        r = requests.get(UPDATE_SCRIPT_URL, timeout=20, stream=True); r.raise_for_status()
        cur = Path(sys.executable if getattr(sys,'frozen',False) else os.path.abspath(__file__))
        tmp = cur.with_suffix('.new'); tot = int(r.headers.get('content-length', 1)); recv = 0
        with open(tmp, 'wb') as f:
            for chunk in r.iter_content(8192):
                f.write(chunk); recv += len(chunk)
                pcb(0.05 + 0.85*(recv/tot), "Downloading…")
        pcb(0.92, "Installing…")
        if IS_WIN:
            bat = CONFIG_DIR/"update.bat"
            bat.write_text(f'@echo off\ntimeout /t 1 >nul\nmove /y "{tmp}" "{cur}"\nstart "" "{cur}"\ndel "%~f0"\n')
            subprocess.Popen(['cmd','/c',str(bat)], creationflags=subprocess.CREATE_NO_WINDOW)
        else:
            import shutil; shutil.move(str(tmp), str(cur)); os.chmod(str(cur), 0o755)
            subprocess.Popen([sys.executable, str(cur)])
        pcb(1.0, "Done!"); dcb(True, ""); time.sleep(0.8); os._exit(0)
    except Exception as e: dcb(False, str(e))

# ─────────────────────────────────────────────────────────────────
#  THEMES
# ─────────────────────────────────────────────────────────────────
# Each theme dict drives both PIL rendering and tkinter widget colours.
DARK = {
    "bg":          "#090a1a",
    "bg_rgb":      (9, 10, 26),
    "card_fill":   (24, 27, 68, 105),   # semi-transparent — orbs bleed through
    "card_rim":    (255, 255, 255, 30),  # subtle 1px rim
    "card_bg":     "#0d1028",            # tkinter frame bg
    "card_rim_tk": "#1a1f48",
    "nav_bg":      "#0d1028",
    "text_hi":     "#eceeff",
    "text_med":    "#7e85b8",
    "text_lo":     "#333760",
    "accent":      "#7b9ff5",
    "accent_rgb":  (123, 159, 245),
    "sage":        "#5ec49a",
    "rose":        "#c96e82",
    "amber":       "#c49640",
    "break_col":   "#d97060",
    "orbs": [
        (0.13, 0.11, 200, (65, 52, 160), 68),
        (0.88, 0.86, 190, (36, 50, 145), 62),
        (0.50, 0.38, 155, (40, 75, 135), 42),
        (0.85, 0.14, 125, (82, 40, 150), 38),
    ],
    "dot_grid":    (255, 255, 255, 9),
}

LIGHT = {
    "bg":          "#f0f2fa",
    "bg_rgb":      (240, 242, 250),
    "card_fill":   (255, 255, 255, 160),   # near-white frosted
    "card_rim":    (100, 110, 200, 38),
    "card_bg":     "#f6f7ff",
    "card_rim_tk": "#d0d4ee",
    "nav_bg":      "#f6f7ff",
    "text_hi":     "#0d0f26",
    "text_med":    "#535880",
    "text_lo":     "#b0b5d0",
    "accent":      "#4a7ef0",
    "accent_rgb":  (74, 126, 240),
    "sage":        "#2d9c78",
    "rose":        "#b04060",
    "amber":       "#9a7220",
    "break_col":   "#c04838",
    "orbs": [
        (0.13, 0.11, 200, (200, 210, 255), 55),
        (0.88, 0.86, 190, (190, 210, 255), 50),
        (0.50, 0.38, 155, (210, 230, 255), 38),
        (0.85, 0.14, 125, (220, 200, 255), 35),
    ],
    "dot_grid":    (60, 70, 180, 12),
}

def _detect_system_theme() -> str:
    """Returns 'dark' or 'light' based on OS preference."""
    try:
        if IS_MAC:
            result = subprocess.run(
                ['defaults', 'read', '-g', 'AppleInterfaceStyle'],
                capture_output=True, text=True, timeout=2)
            return 'dark' if 'dark' in result.stdout.lower() else 'light'
        if IS_WIN:
            import winreg
            key = winreg.OpenKey(winreg.HKEY_CURRENT_USER,
                r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")
            val, _ = winreg.QueryValueEx(key, "AppsUseLightTheme")
            return 'light' if val == 1 else 'dark'
    except Exception:
        pass
    return 'dark'

def _resolve_palette(name: str) -> dict:
    if name == 'system': name = _detect_system_theme()
    return LIGHT if name == 'light' else DARK

# ─────────────────────────────────────────────────────────────────
#  FONT RESOLUTION
# ─────────────────────────────────────────────────────────────────
def _resolve_font():
    root_tmp = tk.Tk(); root_tmp.withdraw()
    avail = set(tkfont.families()); root_tmp.destroy()
    for f in (["SF Pro Display", "SF Pro Text", "Helvetica Neue", "Helvetica"]
              if IS_MAC else
              ["Segoe UI Variable Display", "Segoe UI Variable", "Segoe UI","Calibri"]) + \
             ["Gill Sans MT", "Gill Sans", "Trebuchet MS", "Georgia"]:
        if f in avail: return
    return "TkDefaultFont"

# ─────────────────────────────────────────────────────────────────
#  LAYOUT CONSTANTS
# ─────────────────────────────────────────────────────────────────
W, H         = 420, 620
NAV_PAD_X    = 14          # nav pill horizontal inset from window edge
NAV_PAD_BOT  = 10          # nav pill bottom padding from window bottom
NAV_H        = 52          # nav pill height
NAV_R        = 20          # nav pill corner radius
NAV_Y        = H - NAV_PAD_BOT - NAV_H   # nav pill top y = 558
NAV_W        = W - NAV_PAD_X * 2         # nav pill width = 392
PANEL_H      = NAV_Y - 6  # content panel height (6px gap above nav) = 552
CARD_R       = 16          # global card corner radius
PAD_X        = 16          # horizontal page padding

# ─────────────────────────────────────────────────────────────────
#  PIL RENDERING
# ─────────────────────────────────────────────────────────────────
def _render_bg(P: dict, w=W, h=H):
    if not HAS_PIL: return None
    base = Image.new("RGB", (w, h), P["bg"]).convert("RGBA")
    for fx, fy, r, rgb, a in P["orbs"]:
        cx, cy = int(fx*w), int(fy*h)
        lay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d   = ImageDraw.Draw(lay)
        for i in range(r, 0, -max(1, r//55)):
            al = int(a * (1 - i/r) ** 2.1)
            d.ellipse([cx-i, cy-i, cx+i, cy+i], fill=(*rgb, al))
        base = Image.alpha_composite(base, lay)
    # Dot grid
    grid = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd   = ImageDraw.Draw(grid)
    dr, dg, db, da = P["dot_grid"]
    for x in range(22, w, 28):
        for y in range(22, h, 28):
            gd.ellipse([x-1, y-1, x+1, y+1], fill=(dr, dg, db, da))
    base = Image.alpha_composite(base, grid)
    return ImageTk.PhotoImage(base.convert("RGB"))


def _render_pane(P: dict, w, h, r=CARD_R, fill_override=None, rim_override=None):
    """
    Simple frosted glass pane — semi-transparent fill + 1px rim.
    No shadow, no specular band. Clean and flat.
    """
    if not HAS_PIL: return None
    fill = fill_override or P["card_fill"]
    rim  = rim_override  or P["card_rim"]
    img  = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d    = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w-1, h-1], radius=r, fill=fill)
    d.rounded_rectangle([0, 0, w-1, h-1], radius=r, outline=rim, width=1)
    return ImageTk.PhotoImage(img)


def _render_btn(P: dict, w, h, r=CARD_R, state="idle"):
    """
    Toggle button — same frosted style as cards but tinted green (idle=Start)
    or rose (running=Stop). Fill is semi-transparent so bg shows through.
    """
    if not HAS_PIL: return None
    if state == "idle":
        # sage tinted frosted
        sr, sg, sb = 40, 120, 90
        fr, fg, fb = 60, 180, 130
        fill = (sr, sg, sb, 90)
        rim  = (fr, fg, fb, 120)
    else:
        # rose tinted frosted
        fill = (140, 50, 70, 90)
        rim  = (210, 100, 120, 120)
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d   = ImageDraw.Draw(img)
    d.rounded_rectangle([0, 0, w-1, h-1], radius=r, fill=fill)
    d.rounded_rectangle([0, 0, w-1, h-1], radius=r, outline=rim, width=1)
    return ImageTk.PhotoImage(img)


def _render_nav(P: dict, w=NAV_W, h=NAV_H, r=NAV_R):
    """Floating nav pill — same frosted pane style."""
    if not HAS_PIL: return None
    return _render_pane(P, w, h, r)


# ─────────────────────────────────────────────────────────────────
#  APPLICATION
# ─────────────────────────────────────────────────────────────────
class RoTools:

    TABS = [("afk", "AFK"), ("clicker", "Clicker"), ("log", "Log"), ("version", "Version")]

    def __init__(self):
        self.cfg           = load_settings()
        self.P             = _resolve_palette(self.cfg.get("theme", "system"))
        self.F             = _resolve_font()
        self._refs         = []
        self._panels       = {}
        self._hotkey_lst   = None
        # AFK state
        self.afk_running   = False
        self.afk_cd        = 0
        self._afk_total    = 1
        self._afk_stop     = threading.Event()
        self._afk_start_t  = None
        self._afk_n        = 0
        self._afk_phase    = 0.0
        # Clicker state
        self.clk_running   = False
        self._clk_stop     = threading.Event()
        self._clk_start_t  = None
        self._clk_n        = 0
        self._clk_dur_s    = 0
        self._clk_phase    = 0.0
        # Update
        self._update_ver   = None

        self._build_root()
        self._build_bg()
        self._build_panels()
        self._build_nav()
        self._show_tab("afk")
        self._start_hotkey()
        threading.Thread(target=check_update,
                         args=(lambda v: self.root.after(0, lambda: self._on_update(v)),),
                         daemon=True).start()

    # ── Root ──────────────────────────────────────────────────────
    def _build_root(self):
        self.root = tk.Tk()
        self.root.title(APP_NAME)
        self.root.geometry(f"{W}x{H}")
        self.root.resizable(False, False)
        self.root.configure(bg=self.P["bg"])
        if IS_WIN:
            try:
                import ctypes; self.root.update()
                hwnd = ctypes.windll.user32.FindWindowW(None, APP_NAME)
                if hwnd:
                    ctypes.windll.dwmapi.DwmSetWindowAttribute(
                        hwnd, 38, ctypes.byref(ctypes.c_int(2)), 4)
            except Exception: pass
        if IS_MAC:
            try: self.root.wm_attributes("-alpha", 0.97)
            except Exception: pass
        self.root.protocol("WM_DELETE_WINDOW", self._quit)

    # ── Background ───────────────────────────────────────────────
    def _build_bg(self):
        if hasattr(self, '_bg_cv'):
            self._bg_cv.destroy()
        self._bg_cv = tk.Canvas(self.root, width=W, height=H,
                                 highlightthickness=0, bg=self.P["bg"])
        self._bg_cv.place(x=0, y=0)
        if HAS_PIL:
            img = _render_bg(self.P)
            if img:
                self._refs.append(img)
                self._bg_cv.create_image(0, 0, image=img, anchor="nw")

    # ── Glass pane helper ─────────────────────────────────────────
    def _pane(self, parent, x, y, w, h, r=CARD_R):
        """Place a frosted pane and return its inner tk.Frame."""
        if HAS_PIL:
            img = _render_pane(self.P, w, h, r)
            if img:
                self._refs.append(img)
                tk.Label(parent, image=img, bd=0, bg=self.P["bg"]).place(x=x, y=y)
        frm = tk.Frame(parent, bg=self.P["card_bg"], bd=0)
        frm.place(x=x+1, y=y+1, width=w-2, height=h-2)
        return frm

    # ── Progress bar helper ───────────────────────────────────────
    def _prog(self, parent, x, y, w=None):
        bw  = w or (W - PAD_X*2 - 30)
        cv  = tk.Canvas(parent, width=bw, height=3,
                        bg=self.P["card_bg"], highlightthickness=0)
        cv.place(x=x, y=y)
        cv.create_rectangle(0, 0, bw, 3, fill=self.P["card_rim_tk"], outline="")
        bar = cv.create_rectangle(0, 0, 0, 3, fill=self.P["accent"], outline="")
        return cv, bar, bw

    # ── Slider row helper ─────────────────────────────────────────
    def _slider(self, parent, label, var, y, suffix, lo, hi):
        P = self.P; F = self.F; cbg = P["card_bg"]
        tk.Label(parent, text=label, bg=cbg, fg=P["text_med"], font=(F, 10)).place(x=16, y=y)
        val = tk.Label(parent, text=f"{int(var.get())}{suffix}",
                        bg=cbg, fg=P["accent"], font=(F, 10, "bold"))
        val.place(x=W - 88, y=y)
        st = ttk.Style(); st.theme_use("clam")
        st.configure("RT.Horizontal.TScale", background=cbg, troughcolor=P["card_rim_tk"],
                      sliderthickness=16, sliderrelief="flat", borderwidth=0)
        sld = ttk.Scale(parent, from_=lo, to=hi, orient="horizontal", variable=var,
                         style="RT.Horizontal.TScale",
                         command=lambda v, vl=val, s=suffix: vl.configure(text=f"{int(float(v))}{s}"))
        sld.place(x=16, y=y+22, width=W - 76)
        return sld

    # ── Status dot helper ─────────────────────────────────────────
    def _dot(self, parent, x, y):
        cv = tk.Canvas(parent, width=8, height=8, bg=self.P["card_bg"], highlightthickness=0)
        cv.place(x=x, y=y)
        d = cv.create_oval(0, 0, 8, 8, fill=self.P["text_lo"], outline="")
        return cv, d

    # ── Toggle button ─────────────────────────────────────────────
    def _toggle_btn(self, parent, x, y, w, h, on_start, on_stop):
        """
        Single rounded button that flips between Start and Stop.
        Returns an object with .set_running(bool) method.
        """
        P = self.P; F = self.F
        state = {"running": False}
        cv    = tk.Canvas(parent, width=w, height=h, bd=0, highlightthickness=0,
                           bg=P["bg"])
        cv.place(x=x, y=y)

        # PIL images for both states
        imgs = {}
        if HAS_PIL:
            imgs["idle"]    = _render_btn(P, w, h, CARD_R, "idle")
            imgs["running"] = _render_btn(P, w, h, CARD_R, "running")
            self._refs.extend(imgs.values())

        bg_item  = cv.create_image(0, 0, anchor="nw",
                                    image=imgs.get("idle")) if imgs else None
        lbl_item = cv.create_text(w//2, h//2, text="Start",
                                   font=(F, 13, "bold"),
                                   fill=P["sage"])

        def _click(e):
            if not state["running"]:
                on_start()
            else:
                on_stop()

        def set_running(running):
            state["running"] = running
            if HAS_PIL and imgs:
                key = "running" if running else "idle"
                cv.itemconfig(bg_item, image=imgs[key])
            cv.itemconfig(lbl_item,
                           text="Stop" if running else "Start",
                           fill=P["rose"] if running else P["sage"])

        cv.bind("<Button-1>", _click)
        obj = type("Btn", (), {"set_running": staticmethod(set_running)})()
        return obj

    # ── Navigation ────────────────────────────────────────────────
    def _build_nav(self):
        P = self.P; F = self.F

        if hasattr(self, '_nav_frame'):
            self._nav_frame.destroy()

        # Frosted pill
        self._nav_frame = tk.Frame(self.root, bg=P["card_bg"], bd=0)
        self._nav_frame.place(x=NAV_PAD_X, y=NAV_Y, width=NAV_W, height=NAV_H)

        if HAS_PIL:
            nav_img = _render_nav(P)
            if nav_img:
                self._refs.append(nav_img)
                nav_bg_lbl = tk.Label(self.root, image=nav_img, bd=0, bg=P["bg"])
                nav_bg_lbl.place(x=NAV_PAD_X, y=NAV_Y)
                nav_bg_lbl.lower(self._nav_frame)

        tab_w = NAV_W // len(self.TABS)
        self._nav_labels = {}
        self._nav_lines  = {}

        for i, (key, label) in enumerate(self.TABS):
            x = i * tab_w
            lbl = tk.Label(self._nav_frame, text=label, bg=P["card_bg"],
                           fg=P["text_lo"], font=(F, 10), cursor="hand2")
            lbl.place(x=x, y=0, width=tab_w, height=NAV_H - 4)
            lbl.bind("<Button-1>", lambda e, k=key: self._show_tab(k))
            self._nav_labels[key] = lbl

            line = tk.Frame(self._nav_frame, bg=P["card_bg"], height=2)
            line.place(x=x+16, y=NAV_H-4, width=tab_w-32, height=2)
            self._nav_lines[key] = line

        self._nav_frame.lift()

    def _show_tab(self, key):
        self._active_tab = key
        P = self.P; F = self.F
        for k, lbl in self._nav_labels.items():
            active = k == key
            lbl.configure(fg=P["text_hi"] if active else P["text_lo"],
                           font=(F, 10, "bold") if active else (F, 10))
            self._nav_lines[k].configure(bg=P["accent"] if active else P["card_bg"])
        for k, pnl in self._panels.items():
            pnl.place(x=0, y=0, width=W, height=PANEL_H) if k == key \
            else pnl.place_forget()

    # ── Rebuild everything on theme change ────────────────────────
    def _build_panels(self):
        for p in self._panels.values(): p.destroy()
        self._panels.clear()
        self._build_afk()
        self._build_clicker()
        self._build_log()
        self._build_version()

    def _retheme(self, theme_name: str):
        self.cfg["theme"] = theme_name
        save_settings(self.cfg)
        self.P = _resolve_palette(theme_name)
        self.root.configure(bg=self.P["bg"])
        self._refs.clear()
        self._build_bg()
        self._build_panels()
        self._build_nav()
        # Restore active tab state
        key = getattr(self, '_active_tab', 'afk')
        self._show_tab(key)
        # Restore running states if active
        if self.afk_running:
            self._afk_toggle_btn.set_running(True)
        if self.clk_running:
            self._clk_toggle_btn.set_running(True)

    # ─────────────────────────────────────────────────────────────
    #  PAGE HEADER  (shared across all tabs)
    # ─────────────────────────────────────────────────────────────
    def _header(self, parent, subtitle):
        P = self.P; F = self.F
        tk.Label(parent, text=APP_NAME, bg=P["bg"], fg=P["text_hi"],
                 font=(F, 20, "bold")).place(x=24, y=16)
        tk.Label(parent, text=subtitle, bg=P["bg"], fg=P["text_med"],
                 font=(F, 10)).place(x=26, y=44)

    # ─────────────────────────────────────────────────────────────
    #  AFK MOVER TAB
    #  Header y=16-60  Status y=62  Interval y=202  Detect y=380
    #  Button y=428
    # ─────────────────────────────────────────────────────────────
    def _build_afk(self):
        P = self.P; F = self.F
        pnl = tk.Frame(self.root, bg=P["bg"])
        self._panels["afk"] = pnl

        self._header(pnl, "AFK Mover")

        # Status card  y=62  h=130
        sc = self._pane(pnl, PAD_X, 62, W - PAD_X*2, 130)

        self._afk_dot_cv, self._afk_dot_id = self._dot(sc, 16, 16)
        self._afk_status_lbl = tk.Label(sc, text="Idle", bg=P["card_bg"],
                                         fg=P["text_med"], font=(F, 11))
        self._afk_status_lbl.place(x=32, y=12)

        self._afk_cd_lbl = tk.Label(sc, text="—", bg=P["card_bg"],
                                     fg=P["text_hi"], font=(F, 30))
        self._afk_cd_lbl.place(x=14, y=30)

        tk.Label(sc, text="until next action", bg=P["card_bg"],
                 fg=P["text_lo"], font=(F, 9)).place(x=17, y=76)

        self._afk_prog_cv, self._afk_prog_bar, _ = self._prog(sc, 14, 94)

        self._afk_stats_lbl = tk.Label(sc, text="No session yet",
                                        bg=P["card_bg"], fg=P["text_lo"], font=(F, 9))
        self._afk_stats_lbl.place(x=14, y=106)

        # Interval card  y=202  h=168
        ic = self._pane(pnl, PAD_X, 202, W - PAD_X*2, 168)

        tk.Label(ic, text="Interval settings", bg=P["card_bg"],
                 fg=P["text_med"], font=(F, 10)).place(x=16, y=12)
        tk.Label(ic, text="Max 18 min — Roblox times out after 20 min idle",
                 bg=P["card_bg"], fg=P["amber"], font=(F, 9),
                 wraplength=W - 64, justify="left").place(x=16, y=32)

        self._afk_min_var = tk.DoubleVar(value=self.cfg["min_interval"])
        self._afk_max_var = tk.DoubleVar(value=self.cfg["max_interval"])
        self._afk_min_sld = self._slider(ic, "Minimum", self._afk_min_var,
                                          60, " min", MIN_INTERVAL_MIN, MAX_INTERVAL_MIN)
        self._afk_max_sld = self._slider(ic, "Maximum", self._afk_max_var,
                                          110, " min", MIN_INTERVAL_MIN, MAX_INTERVAL_MIN)

        save_lbl = tk.Label(ic, text="Save", bg=P["card_bg"], fg=P["accent"],
                             font=(F, 10, "bold"), cursor="hand2")
        save_lbl.place(x=16, y=150)
        save_lbl.bind("<Button-1>", lambda e: self._afk_save())

        # Roblox detection pill  y=380  h=36
        rp = self._pane(pnl, PAD_X, 380, W - PAD_X*2, 36, r=12)
        self._rb_dot_lbl = tk.Label(rp, text="●", bg=P["card_bg"],
                                     fg=P["text_lo"], font=(F, 8))
        self._rb_dot_lbl.place(x=14, y=11)
        self._rb_text_lbl = tk.Label(rp, text="Roblox not detected",
                                      bg=P["card_bg"], fg=P["text_lo"], font=(F, 10))
        self._rb_text_lbl.place(x=28, y=10)
        self.root.after(1500, self._poll_roblox)

        # Toggle button  y=428  h=44
        BW = W - PAD_X*2
        self._afk_toggle_btn = self._toggle_btn(
            pnl, PAD_X, 428, BW, 44, self._afk_start, self._afk_stop_cmd)
        if self.afk_running:
            self._afk_toggle_btn.set_running(True)

    def _afk_save(self):
        min_v = max(MIN_INTERVAL_MIN, int(self._afk_min_var.get()))
        max_v = min(MAX_INTERVAL_MIN, max(min_v, int(self._afk_max_var.get())))
        self._afk_min_var.set(min_v); self._afk_max_var.set(max_v)
        self.cfg.update(min_interval=min_v, max_interval=max_v)
        save_settings(self.cfg)
        self._log_add("AFK settings saved.", "info")

    def _poll_roblox(self):
        if _roblox_running():
            self._rb_dot_lbl.configure(fg=self.P["sage"])
            self._rb_text_lbl.configure(text="Roblox is running", fg=self.P["sage"])
        else:
            self._rb_dot_lbl.configure(fg=self.P["text_lo"])
            self._rb_text_lbl.configure(text="Roblox not detected", fg=self.P["text_lo"])
        self.root.after(3000, self._poll_roblox)

    def _afk_start(self):
        if self.afk_running: return
        self.afk_running = True; self._afk_stop.clear()
        self._afk_start_t = time.time(); self._afk_n = 0
        min_v = max(MIN_INTERVAL_MIN, int(self._afk_min_var.get()))
        max_v = min(MAX_INTERVAL_MIN, max(min_v, int(self._afk_max_var.get())))
        self.afk_cd = random.randint(min_v*60, max_v*60); self._afk_total = self.afk_cd
        self._afk_min_sld.configure(state="disabled")
        self._afk_max_sld.configure(state="disabled")
        self._afk_status_lbl.configure(text="Running", fg=self.P["sage"])
        self._afk_toggle_btn.set_running(True)
        self._log_add(f"AFK Mover started · {min_v}–{max_v} min", "info")
        self._afk_pulse()
        threading.Thread(target=self._afk_loop, daemon=True).start()

    def _afk_stop_cmd(self):
        if not self.afk_running: return
        self.afk_running = False; self._afk_stop.set()
        self._afk_min_sld.configure(state="normal")
        self._afk_max_sld.configure(state="normal")
        self._afk_status_lbl.configure(text="Idle", fg=self.P["text_med"])
        self._afk_cd_lbl.configure(text="—")
        self._afk_update_prog(0)
        self._afk_dot_cv.itemconfig(self._afk_dot_id, fill=self.P["text_lo"])
        self._afk_toggle_btn.set_running(False)
        self._log_add("AFK Mover stopped.", "warn")

    def _afk_loop(self):
        while self.afk_running and not self._afk_stop.is_set():
            if self.afk_cd <= 0:
                self._safe(lambda: self._afk_cd_lbl.configure(text="Now"))
                self._afk_do()
                if not self.afk_running: break
                min_v = max(MIN_INTERVAL_MIN, int(self._afk_min_var.get()))
                max_v = min(MAX_INTERVAL_MIN, max(min_v, int(self._afk_max_var.get())))
                self.afk_cd = random.randint(min_v*60, max_v*60); self._afk_total = self.afk_cd
            else:
                m, s = divmod(self.afk_cd, 60); ratio = 1 - self.afk_cd/max(1, self._afk_total)
                self._safe(lambda m=m, s=s: self._afk_cd_lbl.configure(text=f"{m}:{s:02d}"))
                self._safe(lambda r=ratio: self._afk_update_prog(r))
                self._safe(self._afk_tick_stats)
                self.afk_cd -= 1; time.sleep(1)

    def _afk_do(self):
        if not _roblox_running():
            self._safe(lambda: self._afk_status_lbl.configure(text="Roblox not found", fg=self.P["amber"]))
            self._safe(lambda: self._log_add("Roblox not running — skipped", "warn")); return
        _focus_roblox()
        pattern = _unique_pattern()
        for key, hold in pattern: _send_key(key, hold)
        self._afk_n += 1
        key_str = ", ".join(k.upper() for k, _ in pattern)
        self._safe(lambda s=key_str: self._log_add(s, "action"))
        self._safe(lambda: self._afk_status_lbl.configure(text="Running", fg=self.P["sage"]))

    def _afk_tick_stats(self):
        if not self._afk_start_t: return
        e = int(time.time()-self._afk_start_t); m, s = divmod(e,60); h, m = divmod(m,60)
        self._afk_stats_lbl.configure(
            text=f"{self._afk_n} actions · {h}:{m:02d}:{s:02d}" if h else f"{self._afk_n} actions · {m}:{s:02d}")

    def _afk_update_prog(self, r):
        bw = int((W-PAD_X*2-30)*max(0,min(1,r)))
        c  = self.P["accent"] if r < 0.65 else self.P["amber"] if r < 0.85 else self.P["rose"]
        self._afk_prog_cv.coords(self._afk_prog_bar, 0,0,bw,3)
        self._afk_prog_cv.itemconfig(self._afk_prog_bar, fill=c)

    def _afk_pulse(self):
        if not self.afk_running:
            self._afk_dot_cv.itemconfig(self._afk_dot_id, fill=self.P["text_lo"]); return
        self._afk_phase = (self._afk_phase + 0.10) % (2*math.pi)
        t = (math.sin(self._afk_phase)+1)/2
        r_ = int(55+t*40); g_ = int(150+t*42); b_ = int(120+t*32)
        self._afk_dot_cv.itemconfig(self._afk_dot_id, fill=f"#{r_:02x}{g_:02x}{b_:02x}")
        self.root.after(55, self._afk_pulse)

    # ─────────────────────────────────────────────────────────────
    #  AUTO CLICKER TAB
    #  Header y=16-60  Status y=62  Settings y=184  Emergency y=372
    #  Button y=450
    # ─────────────────────────────────────────────────────────────
    def _build_clicker(self):
        P = self.P; F = self.F
        pnl = tk.Frame(self.root, bg=P["bg"])
        self._panels["clicker"] = pnl

        self._header(pnl, "Auto Clicker")

        # Status card  y=62  h=112
        sc = self._pane(pnl, PAD_X, 62, W-PAD_X*2, 112)

        self._clk_dot_cv, self._clk_dot_id = self._dot(sc, 16, 16)
        self._clk_status_lbl = tk.Label(sc, text="Idle", bg=P["card_bg"],
                                         fg=P["text_med"], font=(F, 11))
        self._clk_status_lbl.place(x=32, y=12)

        self._clk_count_lbl = tk.Label(sc, text="—", bg=P["card_bg"],
                                        fg=P["text_hi"], font=(F, 30))
        self._clk_count_lbl.place(x=14, y=28)

        self._clk_rate_lbl = tk.Label(sc, text="", bg=P["card_bg"],
                                       fg=P["text_med"], font=(F, 9))
        self._clk_rate_lbl.place(x=14, y=74)

        self._clk_rem_lbl = tk.Label(sc, text="", bg=P["card_bg"],
                                      fg=P["text_lo"], font=(F, 9))
        self._clk_rem_lbl.place(x=14, y=90)

        self._clk_prog_cv, self._clk_prog_bar, _ = self._prog(sc, 14, 100)

        # Settings card  y=184  h=178
        cc = self._pane(pnl, PAD_X, 184, W-PAD_X*2, 178)

        tk.Label(cc, text="Click settings", bg=P["card_bg"],
                 fg=P["text_med"], font=(F, 10)).place(x=16, y=12)

        self._clk_cps_var = tk.DoubleVar(value=self.cfg.get("clicker_cps", 5))
        self._clk_dur_var = tk.DoubleVar(value=self.cfg.get("clicker_duration", 0))

        self._clk_cps_sld = self._slider(cc, "Speed", self._clk_cps_var, 34, " cps", 1, 20)
        self._clk_dur_sld = self._slider(cc, "Duration  (0 = unlimited)",
                                          self._clk_dur_var, 90, " min", 0, 60)

        self._clk_dur_hint = tk.Label(cc, text="Unlimited — runs until stopped",
                                       bg=P["card_bg"], fg=P["text_lo"], font=(F, 9))
        self._clk_dur_hint.place(x=16, y=140)
        self._clk_dur_var.trace_add("write", self._clk_dur_hint_update)

        save_c = tk.Label(cc, text="Save", bg=P["card_bg"], fg=P["accent"],
                           font=(F, 10, "bold"), cursor="hand2")
        save_c.place(x=16, y=158)
        save_c.bind("<Button-1>", lambda e: self._clk_save())

        # Emergency stop card  y=372  h=68
        ec = self._pane(pnl, PAD_X, 372, W-PAD_X*2, 68, r=CARD_R)
        tk.Frame(ec, bg=P["break_col"], width=3).place(x=0, y=0, width=3, height=68)

        hotkey_str = "F6" if HAS_PYNPUT else "Stop button only"
        tk.Label(ec, text="Emergency stop", bg=P["card_bg"],
                 fg=P["break_col"], font=(F, 11, "bold")).place(x=18, y=10)
        tk.Label(ec,
                 text=f"Press {hotkey_str} globally — works even while Roblox is focused.",
                 bg=P["card_bg"], fg=P["text_med"], font=(F, 9),
                 wraplength=W-72, justify="left").place(x=18, y=30)
        tk.Label(ec,
                 text="Stops both the clicker and AFK Mover immediately." if HAS_PYNPUT
                       else "Install pynput for global hotkey: pip install pynput",
                 bg=P["card_bg"], fg=P["text_lo"], font=(F, 9)).place(x=18, y=48)

        # Toggle button  y=450  h=44
        BW = W - PAD_X*2
        self._clk_toggle_btn = self._toggle_btn(
            pnl, PAD_X, 450, BW, 44, self._clk_start, self._clk_stop_cmd)
        if self.clk_running:
            self._clk_toggle_btn.set_running(True)

    def _clk_dur_hint_update(self, *_):
        v = int(self._clk_dur_var.get())
        self._clk_dur_hint.configure(
            text="Unlimited — runs until stopped" if v == 0
                  else f"Will stop after {v} minute{'s' if v!=1 else ''}")

    def _clk_save(self):
        cps = max(1, min(20, int(self._clk_cps_var.get())))
        dur = max(0, min(60, int(self._clk_dur_var.get())))
        self._clk_cps_var.set(cps); self._clk_dur_var.set(dur)
        self.cfg.update(clicker_cps=cps, clicker_duration=dur)
        save_settings(self.cfg); self._log_add("Clicker settings saved.", "info")

    def _clk_start(self):
        if self.clk_running: return
        if not HAS_PYNPUT and not IS_WIN:
            messagebox.showwarning("Missing dependency",
                "Install pynput for auto-clicking on macOS:\n  pip install pynput",
                parent=self.root); return
        self.clk_running = True; self._clk_stop.clear()
        self._clk_start_t = time.time(); self._clk_n = 0
        cps = max(1, int(self._clk_cps_var.get()))
        dur = int(self._clk_dur_var.get())
        self._clk_dur_s = dur * 60 if dur > 0 else 0
        self._clk_cps_sld.configure(state="disabled")
        self._clk_dur_sld.configure(state="disabled")
        self._clk_status_lbl.configure(text="Clicking", fg=self.P["sage"])
        self._clk_rate_lbl.configure(text=f"{cps} clicks/sec")
        self._clk_toggle_btn.set_running(True)
        dur_str = f"{dur} min" if dur else "unlimited"
        self._log_add(f"Auto Clicker started · {cps} cps · {dur_str}", "info")
        self._clk_pulse()
        threading.Thread(target=self._clk_loop, args=(cps,), daemon=True).start()

    def _clk_stop_cmd(self):
        if not self.clk_running: return
        self.clk_running = False; self._clk_stop.set()
        self._clk_cps_sld.configure(state="normal")
        self._clk_dur_sld.configure(state="normal")
        self._clk_status_lbl.configure(text="Idle", fg=self.P["text_med"])
        self._clk_count_lbl.configure(text="—")
        self._clk_rate_lbl.configure(text=""); self._clk_rem_lbl.configure(text="")
        self._clk_update_prog(0)
        self._clk_dot_cv.itemconfig(self._clk_dot_id, fill=self.P["text_lo"])
        self._clk_toggle_btn.set_running(False)
        self._log_add("Auto Clicker stopped.", "warn")

    def _clk_loop(self, cps):
        interval = 1.0 / max(1, cps)
        while self.clk_running and not self._clk_stop.is_set():
            if self._clk_dur_s > 0 and (time.time()-self._clk_start_t) >= self._clk_dur_s:
                self._safe(self._clk_stop_cmd); break
            t0 = time.time()
            try: _do_click(); self._clk_n += 1
            except Exception: pass
            if self._clk_n % 10 == 0: self._safe(self._clk_update_ui)
            sleep = interval - (time.time()-t0)
            if sleep > 0: time.sleep(sleep)

    def _clk_update_ui(self):
        self._clk_count_lbl.configure(text=f"{self._clk_n:,}")
        if self._clk_dur_s > 0 and self._clk_start_t:
            rem = max(0, self._clk_dur_s - (time.time()-self._clk_start_t))
            m, s = divmod(int(rem), 60)
            self._clk_rem_lbl.configure(text=f"{m}:{s:02d} remaining")
            self._clk_update_prog((time.time()-self._clk_start_t)/self._clk_dur_s)

    def _clk_update_prog(self, r):
        bw = int((W-PAD_X*2-30)*max(0,min(1,r)))
        c  = self.P["accent"] if r < 0.65 else self.P["amber"] if r < 0.85 else self.P["rose"]
        self._clk_prog_cv.coords(self._clk_prog_bar, 0,0,bw,3)
        self._clk_prog_cv.itemconfig(self._clk_prog_bar, fill=c)

    def _clk_pulse(self):
        if not self.clk_running:
            self._clk_dot_cv.itemconfig(self._clk_dot_id, fill=self.P["text_lo"]); return
        self._clk_phase = (self._clk_phase+0.12)%(2*math.pi)
        t = (math.sin(self._clk_phase)+1)/2
        r_ = int(75+t*45); g_ = int(105+t*32); b_ = int(195+t*45)
        self._clk_dot_cv.itemconfig(self._clk_dot_id, fill=f"#{r_:02x}{g_:02x}{b_:02x}")
        self.root.after(45, self._clk_pulse)

    # ─────────────────────────────────────────────────────────────
    #  LOG TAB
    # ─────────────────────────────────────────────────────────────
    def _build_log(self):
        P = self.P; F = self.F
        pnl = tk.Frame(self.root, bg=P["bg"])
        self._panels["log"] = pnl

        tk.Label(pnl, text=APP_NAME, bg=P["bg"], fg=P["text_hi"],
                 font=(F, 20, "bold")).place(x=24, y=16)
        tk.Label(pnl, text="Log", bg=P["bg"], fg=P["text_med"],
                 font=(F, 10)).place(x=26, y=44)

        clr = tk.Label(pnl, text="Clear", bg=P["bg"], fg=P["text_lo"],
                        font=(F, 10), cursor="hand2")
        clr.place(x=W-58, y=22)
        clr.bind("<Button-1>", lambda e: self._clear_log())

        lc = self._pane(pnl, PAD_X, 62, W-PAD_X*2, PANEL_H-74)
        lf = "Menlo" if IS_MAC else "Consolas"
        self._log_txt = tk.Text(lc, bg=P["card_bg"], fg=P["text_med"], font=(lf, 9),
                                 relief="flat", bd=0, insertbackground=P["accent"],
                                 selectbackground=P["card_rim_tk"],
                                 wrap="word", state="disabled")
        self._log_txt.place(x=12, y=10, width=W-PAD_X*2-40, height=PANEL_H-114)
        sb = ttk.Scrollbar(lc, orient="vertical", command=self._log_txt.yview)
        sb.place(x=W-PAD_X*2-26, y=10, height=PANEL_H-114)
        self._log_txt.configure(yscrollcommand=sb.set)
        for tag, col in [("ts", P["text_lo"]), ("action", P["accent"]),
                          ("info", P["sage"]), ("warn", P["amber"]), ("err", P["rose"])]:
            self._log_txt.tag_config(tag, foreground=col)

    def _log_add(self, msg, kind="info"):
        ts = datetime.now().strftime("%H:%M:%S")
        try:
            self._log_txt.configure(state="normal")
            self._log_txt.insert("end", f"{ts}  ", "ts")
            self._log_txt.insert("end", msg+"\n", kind)
            self._log_txt.see("end")
            self._log_txt.configure(state="disabled")
        except Exception: pass
        logging.info(f"[{kind}] {msg}")

    def _clear_log(self):
        try:
            self._log_txt.configure(state="normal")
            self._log_txt.delete("1.0", "end")
            self._log_txt.configure(state="disabled")
        except Exception: pass

    # ─────────────────────────────────────────────────────────────
    #  VERSION TAB
    #  App info y=62  Update y=136  Theme y=226  Notes y=334
    # ─────────────────────────────────────────────────────────────
    def _build_version(self):
        P = self.P; F = self.F
        pnl = tk.Frame(self.root, bg=P["bg"])
        self._panels["version"] = pnl

        tk.Label(pnl, text=APP_NAME, bg=P["bg"], fg=P["text_hi"],
                 font=(F, 20, "bold")).place(x=24, y=16)
        tk.Label(pnl, text="Version", bg=P["bg"], fg=P["text_med"],
                 font=(F, 10)).place(x=26, y=44)

        # App info  y=62  h=62
        vc = self._pane(pnl, PAD_X, 62, W-PAD_X*2, 62)
        tk.Label(vc, text=f"{APP_NAME}  {VERSION}", bg=P["card_bg"],
                 fg=P["text_hi"], font=(F, 13, "bold")).place(x=16, y=12)
        tk.Label(vc, text=f"{PLAT} · {ARCH} · {BACKEND}",
                 bg=P["card_bg"], fg=P["text_lo"], font=(F, 9)).place(x=16, y=36)

        # Update  y=134  h=76
        uc = self._pane(pnl, PAD_X, 134, W-PAD_X*2, 76)
        self._upd_status = tk.Label(uc, text="Checking for updates…",
                                     bg=P["card_bg"], fg=P["text_lo"], font=(F, 10))
        self._upd_status.place(x=16, y=10)
        self._upd_btn = tk.Label(uc, text="Check for updates",
                                  bg=P["card_bg"], fg=P["accent"],
                                  font=(F, 10, "bold"), cursor="hand2")
        self._upd_btn.place(x=16, y=32)
        self._upd_btn.bind("<Button-1>", lambda e: self._manual_check())
        self._upd_prog_cv = tk.Canvas(uc, width=W-64, height=2,
                                       bg=P["card_bg"], highlightthickness=0)
        self._upd_prog_cv.place(x=16, y=62)
        self._upd_prog_cv.create_rectangle(0,0,W-64,2, fill=P["card_rim_tk"], outline="")
        self._upd_prog_bar = self._upd_prog_cv.create_rectangle(
            0,0,0,2, fill=P["accent"], outline="")

        # Theme  y=220  h=104
        tc = self._pane(pnl, PAD_X, 220, W-PAD_X*2, 104)
        tk.Label(tc, text="Appearance", bg=P["card_bg"],
                 fg=P["text_med"], font=(F, 10)).place(x=16, y=12)

        self._theme_var = tk.StringVar(value=self.cfg.get("theme", "system"))
        theme_opts = [("Light", "light"), ("Dark", "dark"), ("System", "system")]
        for i, (label, val) in enumerate(theme_opts):
            rb = tk.Radiobutton(tc, text=label, variable=self._theme_var, value=val,
                                 bg=P["card_bg"], fg=P["text_med"],
                                 selectcolor=P["card_bg"],
                                 activebackground=P["card_bg"],
                                 activeforeground=P["text_hi"],
                                 font=(F, 10), cursor="hand2",
                                 command=lambda v=val: self._retheme(v))
            rb.place(x=16 + i*116, y=36)

        tk.Label(tc, text="Takes effect immediately. Preference is saved.",
                 bg=P["card_bg"], fg=P["text_lo"], font=(F, 9)).place(x=16, y=72)

        # Notes  y=334
        nc = self._pane(pnl, PAD_X, 334, W-PAD_X*2, PANEL_H-348)
        tk.Label(nc, text="What's new", bg=P["card_bg"],
                 fg=P["text_med"], font=(F, 10)).place(x=16, y=10)
        nt = tk.Text(nc, bg=P["card_bg"], fg=P["text_med"], font=(F, 9),
                     relief="flat", bd=0, wrap="word", state="normal")
        nt.place(x=16, y=30, width=W-PAD_X*2-38, height=PANEL_H-408)
        nt.insert("1.0", PATCH_NOTES); nt.configure(state="disabled")

    def _manual_check(self):
        self._upd_status.configure(text="Checking…", fg=self.P["text_lo"])
        threading.Thread(target=check_update,
                         args=(lambda v: self.root.after(0, lambda: self._on_update(v)),),
                         daemon=True).start()

    def _on_update(self, ver):
        if ver:
            self._update_ver = ver
            self._upd_status.configure(text=f"Update available — v{ver}", fg=self.P["amber"])
            self._upd_btn.configure(text="Install update", fg=self.P["sage"])
            self._upd_btn.unbind("<Button-1>")
            self._upd_btn.bind("<Button-1>", lambda e: self._run_update())
        else:
            self._upd_status.configure(text="You're up to date.", fg=self.P["sage"])
            self._upd_btn.configure(text="Check for updates", fg=self.P["accent"])

    def _run_update(self):
        if not self._update_ver: return
        if not messagebox.askyesno("Install update",
            f"Install v{self._update_ver}?\nRoTools will restart automatically.",
            parent=self.root): return
        def progress(r, msg):
            bw = int((W-64)*r)
            self.root.after(0, lambda: (
                self._upd_prog_cv.coords(self._upd_prog_bar, 0,0,bw,2),
                self._upd_status.configure(text=msg)))
        def done(ok, err):
            if not ok: self.root.after(0, lambda: messagebox.showerror(
                "Update failed", err, parent=self.root))
        threading.Thread(target=do_update, args=(self._update_ver, progress, done),
                          daemon=True).start()

    # ─────────────────────────────────────────────────────────────
    #  GLOBAL HOTKEY  (F6)
    # ─────────────────────────────────────────────────────────────
    def _start_hotkey(self):
        if not HAS_PYNPUT: return
        try:
            self._hotkey_lst = pynput_keyboard.GlobalHotKeys({'<f6>': self._emergency_stop})
            self._hotkey_lst.start()
        except Exception: pass

    def _emergency_stop(self):
        if self.clk_running: self.root.after(0, self._clk_stop_cmd)
        if self.afk_running: self.root.after(0, self._afk_stop_cmd)

    # ─────────────────────────────────────────────────────────────
    #  HELPERS
    # ─────────────────────────────────────────────────────────────
    def _safe(self, fn):
        try: self.root.after(0, fn)
        except Exception: pass

    def _quit(self):
        self._afk_stop_cmd(); self._clk_stop_cmd()
        if self._hotkey_lst:
            try: self._hotkey_lst.stop()
            except Exception: pass
        self.root.destroy()

    def run(self):
        self._log_add(f"RoTools {VERSION} · {BACKEND}", "info")
        if not HAS_PYNPUT:
            self._log_add("pynput not found — install for F6 hotkey + clicker: pip install pynput", "warn")
        self.root.mainloop()


# ─────────────────────────────────────────────────────────────────
if __name__ == "__main__":
    RoTools().run()