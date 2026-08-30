@echo off
:: ─────────────────────────────────────────────────
::  build-windows.bat
::  Double-click to install deps and build .exe
:: ─────────────────────────────────────────────────
echo Installing dependencies...
pip install -r requirements-windows.txt

echo.
echo Building Roblox_AFK_Mover.exe...
pyinstaller ^
  --onefile ^
  --windowed ^
  --name "Roblox_AFK_Mover" ^
  --hidden-import "PIL" ^
  --hidden-import "customtkinter" ^
  --hidden-import "pydirectinput" ^
  --hidden-import "pygetwindow" ^
  roblox_afk_mover.py

echo.
echo Done!  dist\Roblox_AFK_Mover.exe is ready.
echo.
pause
