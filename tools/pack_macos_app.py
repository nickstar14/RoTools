"""
pack_macos_app.py - wrap a published osx-arm64 build in a RoTools.app bundle.

Runs on any OS, so a macOS build can be cross-published from Windows or Linux.
The zip it writes carries real 0755 permissions on the bundle's executable,
which a plain "Compress-Archive" on Windows would not.

Usage:
    python tools/pack_macos_app.py <publish-dir> <output-dir> <version>

Example:
    python tools/pack_macos_app.py \
        src/RoTools/bin/Release/net10.0/osx-arm64/publish dist 2.0.0-beta.1
"""
from __future__ import annotations

import os
import shutil
import stat
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLIST_TEMPLATE = ROOT / "build" / "macos" / "Info.plist"
ICON = ROOT / "assets" / "icon.icns"
EXECUTABLE = "RoTools"


def short_version(version: str) -> str:
    """CFBundleShortVersionString must be plain numeric dot-separated."""
    return version.split("-", 1)[0]


def build_bundle(publish_dir: Path, out_dir: Path, version: str) -> Path:
    app = out_dir / "RoTools.app"
    if app.exists():
        shutil.rmtree(app)

    macos_dir = app / "Contents" / "MacOS"
    resources = app / "Contents" / "Resources"
    macos_dir.mkdir(parents=True)
    resources.mkdir(parents=True)

    for item in publish_dir.iterdir():
        target = macos_dir / item.name
        if item.is_dir():
            shutil.copytree(item, target)
        else:
            shutil.copy2(item, target)

    binary = macos_dir / EXECUTABLE
    if not binary.exists():
        raise SystemExit(f"error: {binary} not found - did the publish step run?")
    binary.chmod(binary.stat().st_mode | stat.S_IXUSR | stat.S_IXGRP | stat.S_IXOTH)

    shutil.copy2(ICON, resources / "icon.icns")

    plist = PLIST_TEMPLATE.read_text(encoding="utf-8")
    plist = plist.replace("__SHORT_VERSION__", short_version(version))
    plist = plist.replace("__BUNDLE_VERSION__", version)
    (app / "Contents" / "Info.plist").write_text(plist, encoding="utf-8")

    return app


def zip_bundle(app: Path, out_dir: Path, version: str) -> Path:
    archive = out_dir / f"RoTools-{version}-macos-arm64.zip"
    if archive.exists():
        archive.unlink()

    with zipfile.ZipFile(archive, "w", zipfile.ZIP_DEFLATED) as zf:
        for path in sorted(app.rglob("*")):
            arcname = path.relative_to(app.parent).as_posix()
            if path.is_dir():
                continue
            info = zipfile.ZipInfo(arcname)
            info.compress_type = zipfile.ZIP_DEFLATED
            # macOS refuses to launch the bundle unless its binary is +x. Windows
            # reports every file as executable, so decide from the layout instead:
            # anything directly under Contents/MacOS is program code.
            in_macos_dir = path.parent.name == "MacOS"
            executable = in_macos_dir and (path.name == EXECUTABLE or path.suffix in ("", ".dylib"))
            if os.name != "nt":
                executable = executable or os.access(path, os.X_OK)
            info.external_attr = ((0o755 if executable else 0o644) & 0xFFFF) << 16
            zf.writestr(info, path.read_bytes())

    return archive


def main() -> None:
    if len(sys.argv) != 4:
        raise SystemExit(__doc__)

    publish_dir = Path(sys.argv[1]).resolve()
    out_dir = Path(sys.argv[2]).resolve()
    version = sys.argv[3]

    out_dir.mkdir(parents=True, exist_ok=True)
    app = build_bundle(publish_dir, out_dir, version)
    archive = zip_bundle(app, out_dir, version)

    print(f"bundle : {app}")
    print(f"archive: {archive}  ({archive.stat().st_size / 1_048_576:.1f} MB)")


if __name__ == "__main__":
    main()
