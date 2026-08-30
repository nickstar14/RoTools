"""
checksums.py - write dist/SHA256SUMS.txt in sha256sum format.

CI does this automatically for tagged releases. Run it by hand when publishing a
release manually: the in-app updater refuses to install any download that is not
listed in this file, so it must be uploaded alongside the binaries.

Usage:  python tools/checksums.py [dist-dir]
"""
from __future__ import annotations

import hashlib
import sys
from pathlib import Path

EXTENSIONS = {".exe", ".zip", ".dmg", ".msi", ".pkg"}


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def main() -> None:
    dist = Path(sys.argv[1] if len(sys.argv) > 1 else "dist").resolve()
    if not dist.is_dir():
        raise SystemExit(f"error: {dist} does not exist - build something first")

    files = sorted(p for p in dist.iterdir()
                   if p.is_file() and p.suffix.lower() in EXTENSIONS)
    if not files:
        raise SystemExit(f"error: no release artifacts in {dist}")

    lines = [f"{sha256(path)}  {path.name}" for path in files]
    (dist / "SHA256SUMS.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")

    for line in lines:
        print(line)


if __name__ == "__main__":
    main()
