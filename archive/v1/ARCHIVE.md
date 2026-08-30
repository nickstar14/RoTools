# RoTools v1 (archived)

This directory holds the Python/Tkinter implementation of RoTools exactly as it stood
at version **1.2.0**, before the 2.0 rewrite. Nothing here is built, shipped or
maintained; it is kept for reference and so the history is not lost.

| File | Notes |
|---|---|
| `RoTools.py` | The whole v1 app, 1,162 lines. Unmodified. |
| `README.md` | v1's README. Note that it describes "Roblox AFK Mover v2.0" and refers to `roblox_afk_mover.py` - it was already out of step with the code. |
| `build-windows.bat`, `build-mac.sh` | PyInstaller build scripts. Both reference `roblox_afk_mover.py`, which is not in the repository, so neither worked as committed. |
| `requirements-*.txt` | v1 dependencies. |
| `version.txt` | v1's published version marker (`2.0.0`, which did not match the app's own `1.2.0`). |

## Running it anyway

```bash
pip install -r requirements-windows.txt      # or requirements-mac.txt
python RoTools.py
```

v1 stores its settings in `~/.rotools/settings.json` and its logs in
`~/.rotools/log_<date>.txt`. RoTools 2.0 deliberately uses different filenames
(`settings.v2.json`, `logs/`) in the same directory, so both can coexist.

## Why it was replaced

See [`docs/v1-review.md`](../../docs/v1-review.md) for the full review: absolute pixel
layout that collided on scaled Windows displays, a font resolver that returned
nothing, a glass effect that was drawn and then covered up, and an updater capable of
overwriting a packaged executable with Python source.
