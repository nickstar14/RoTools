#!/bin/bash
# ─────────────────────────────────────────────────
#  build-mac.sh  —  native ARM64 .app
#  chmod +x build-mac.sh && ./build-mac.sh
# ─────────────────────────────────────────────────
set -e

echo "📦 Installing dependencies..."
pip install -r requirements-mac.txt

echo ""
echo "🔨 Building ARM64 .app..."
pyinstaller \
  --onefile \
  --windowed \
  --name "Roblox AFK Mover" \
  --target-arch arm64 \
  --osx-bundle-identifier "com.robloxafkmover.app" \
  --hidden-import "PIL" \
  --hidden-import "customtkinter" \
  --hidden-import "Quartz" \
  --hidden-import "AppKit" \
  roblox_afk_mover.py

echo ""
echo "✅  Built:  dist/Roblox AFK Mover.app"
echo ""
echo "First-launch steps:"
echo "  1. Right-click .app → Open → Open (bypasses Gatekeeper)"
echo "     OR run:  xattr -cr 'dist/Roblox AFK Mover.app'"
echo "  2. System Settings → Privacy & Security → Accessibility"
echo "     → add 'Roblox AFK Mover' ← REQUIRED for key injection"
