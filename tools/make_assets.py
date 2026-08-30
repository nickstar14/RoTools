"""
make_assets.py — regenerate RoTools brand assets from the master artwork.

Reads  : "RoTool uneditieds.png"   (READ-ONLY — never modified)
Writes : assets/logo-wordmark.png  transparent full lockup (icon + wordmark)
         assets/logo-icon.png      transparent emblem only, square
         assets/icon.ico           Windows multi-resolution icon
         assets/icon.icns          macOS icon bundle
         src/RoTools/Assets/*      copies consumed by the app at build time

The background of the master artwork is a smooth grey gradient. It is removed
with a flood fill that walks only across "flat" pixel-to-pixel transitions, so
it stops dead at the artwork's hard black outline while still following the
gradient into every corner.

Usage:  python tools/make_assets.py
"""
from __future__ import annotations

import struct
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT   = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "RoTool uneditieds.png"
ASSETS = ROOT / "assets"
APPASS = ROOT / "src" / "RoTools" / "Assets"

FLAT_THRESHOLD = 10   # max per-channel step still considered "same background"
PASSES         = 24   # scanline flood iterations (row/col alternating)


# ── background removal ────────────────────────────────────────────────────
def _segment_fill(mask: np.ndarray, similar: np.ndarray, axis: int) -> np.ndarray:
    """Spread `mask` along `axis` through runs of `similar` adjacency."""
    if axis == 0:
        mask = mask.T
        similar = similar.T
    h, w = mask.shape
    # similar[:, x] describes the edge between x and x+1  ->  width w-1
    blocked = np.concatenate([np.zeros((h, 1), bool), ~similar], axis=1)
    seg = np.cumsum(blocked, axis=1)
    marked = np.where(mask, seg, -1)
    from_left = np.maximum.accumulate(marked, axis=1) == seg
    from_right = np.maximum.accumulate(marked[:, ::-1], axis=1)[:, ::-1] == seg
    out = mask | from_left | from_right
    return out.T if axis == 0 else out


def cut_background(img: Image.Image) -> Image.Image:
    rgb = np.asarray(img.convert("RGB"), dtype=np.int16)
    h, w, _ = rgb.shape

    sim_h = np.abs(rgb[:, 1:, :] - rgb[:, :-1, :]).max(axis=2) < FLAT_THRESHOLD
    sim_v = np.abs(rgb[1:, :, :] - rgb[:-1, :, :]).max(axis=2) < FLAT_THRESHOLD

    bg = np.zeros((h, w), bool)
    bg[0, :] = bg[-1, :] = True
    bg[:, 0] = bg[:, -1] = True

    for _ in range(PASSES):
        before = bg.sum()
        bg = _segment_fill(bg, sim_h, axis=1)
        bg = _segment_fill(bg, sim_v, axis=0)
        if bg.sum() == before:
            break

    alpha = np.where(bg, 0, 255).astype(np.uint8)
    a = Image.fromarray(alpha, "L")
    # erode 1px to shave the grey fringe, then soften for anti-aliasing
    a = a.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.6))

    out = img.convert("RGBA")
    out.putalpha(a)
    return out


# ── geometry helpers ──────────────────────────────────────────────────────
def trim(img: Image.Image, threshold: int = 8) -> Image.Image:
    a = np.asarray(img.split()[-1])
    ys, xs = np.where(a > threshold)
    return img.crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))


def split_emblem(img: Image.Image, threshold: int = 150) -> int:
    """Column of the gutter between the round emblem and the RoTools wordmark.

    The lockup carries a soft drop shadow that never lets coverage fall to
    zero, so the gutter is the thinnest column in the 20-45% band instead."""
    a = np.asarray(img.split()[-1])
    cols = (a > threshold).sum(axis=0)
    lo, hi = int(len(cols) * 0.20), int(len(cols) * 0.45)
    return lo + int(np.argmin(cols[lo:hi]))


def square(img: Image.Image, size: int, pad: float = 0.055) -> Image.Image:
    img = trim(img)
    inner = int(size * (1 - pad * 2))
    scale = min(inner / img.width, inner / img.height)
    resized = img.resize((max(1, round(img.width * scale)),
                          max(1, round(img.height * scale))), Image.LANCZOS)
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.paste(resized, ((size - resized.width) // 2,
                           (size - resized.height) // 2), resized)
    return canvas


# ── icns writer (works off-macOS; PIL only writes .icns on Darwin) ────────
ICNS_TYPES = [(b"ic07", 128), (b"ic08", 256), (b"ic09", 512),
              (b"ic10", 1024), (b"ic11", 32), (b"ic12", 64),
              (b"ic13", 256), (b"ic14", 512)]


def write_icns(icon: Image.Image, path: Path) -> None:
    import io
    blocks = b""
    for code, size in ICNS_TYPES:
        buf = io.BytesIO()
        icon.resize((size, size), Image.LANCZOS).save(buf, format="PNG")
        data = buf.getvalue()
        blocks += code + struct.pack(">I", len(data) + 8) + data
    path.write_bytes(b"icns" + struct.pack(">I", len(blocks) + 8) + blocks)


# ── main ──────────────────────────────────────────────────────────────────
def main() -> None:
    ASSETS.mkdir(parents=True, exist_ok=True)
    APPASS.mkdir(parents=True, exist_ok=True)

    master = Image.open(SOURCE)
    print(f"source      : {SOURCE.name}  {master.size}")

    cut = cut_background(master)
    lockup = trim(cut)
    print(f"lockup      : {lockup.size}")

    gutter = split_emblem(lockup)
    print(f"emblem gutter: x={gutter}")
    emblem = trim(lockup.crop((0, 0, gutter, lockup.height)))
    print(f"emblem      : {emblem.size}")

    lockup.save(ASSETS / "logo-wordmark.png")
    icon1024 = square(emblem, 1024)
    icon1024.save(ASSETS / "logo-icon.png")

    icon1024.save(ASSETS / "icon.ico",
                  sizes=[(16, 16), (24, 24), (32, 32), (48, 48),
                         (64, 64), (128, 128), (256, 256)])
    write_icns(icon1024, ASSETS / "icon.icns")

    # App-embedded copies. These are sized for the largest the app ever draws
    # them (38 px tall in the sidebar, 76 px on the About page) times a 4x DPI
    # headroom - big enough to stay sharp on any display, small enough that the
    # downscale stays gentle. Lanczos here plus HighQuality sampling in Avalonia
    # is what keeps the logo from looking pixelated.
    lockup_small = lockup.copy()
    lockup_small.thumbnail((560, 560), Image.LANCZOS)
    lockup_small.save(APPASS / "logo-wordmark.png")
    icon1024.resize((320, 320), Image.LANCZOS).save(APPASS / "logo-icon.png")
    (APPASS / "icon.ico").write_bytes((ASSETS / "icon.ico").read_bytes())

    print("done        : assets/ and src/RoTools/Assets/ written")


if __name__ == "__main__":
    main()
