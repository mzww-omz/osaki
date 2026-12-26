#!/usr/bin/env bash
# osaki — macOS ARM64 (Apple Silicon) build script.
#
# Run on an Apple Silicon Mac with the .NET 10 SDK installed:
#   ./scripts/build-macos-arm64.sh
#
# Produces:
#   dist/osaki-macos-arm64/          self-contained publish output
#   dist/osaki.app/                  macOS application bundle (ad-hoc signed)
#
# No Wine, Rosetta, Docker or dev server required. The game runs natively on
# the M-series CPU (osx-arm64 runtime + native arm64 libraries).
set -euo pipefail
cd "$(dirname "$0")/.."

echo "==> Checking .NET SDK"
if ! command -v dotnet >/dev/null 2>&1; then
    echo "ERROR: dotnet not found. Install the .NET 10 SDK: https://dot.net/1"
    exit 1
fi
dotnet --version

echo "==> Publishing self-contained osx-arm64 build"
dotnet publish osaki.Desktop/osaki.Desktop.csproj \
    -c Release \
    -r osx-arm64 \
    --self-contained true \
    -p:PublishSingleFile=false \
    -o dist/osaki-macos-arm64

echo "==> Creating macOS application bundle"
APP=dist/osaki.app
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

cp -R dist/osaki-macos-arm64/. "$APP/Contents/Resources/"

# Launcher executable inside the bundle.
cat > "$APP/Contents/MacOS/osaki" <<'LAUNCHER'
#!/bin/sh
# osaki bundle launcher: exec the self-contained apphost next to the resources.
HERE="$(cd "$(dirname "$0")" && pwd)"
exec "$HERE/../Resources/osaki" "$@"
LAUNCHER
chmod +x "$APP/Contents/MacOS/osaki"

# Icon: build an .icns from the original osaki icon (macOS built-in tools).
if command -v iconutil >/dev/null 2>&1 && command -v sips >/dev/null 2>&1; then
    ICONSET=dist/osaki.iconset
    rm -rf "$ICONSET"
    mkdir -p "$ICONSET"
    for size in 16 32 64 128 256 512; do
        sips -z "$size" "$size" assets/osaki-icon.png --out "$ICONSET/icon_${size}x${size}.png" >/dev/null
        double=$((size * 2))
        sips -z "$double" "$double" assets/osaki-icon.png --out "$ICONSET/icon_${size}x${size}@2x.png" >/dev/null
    done
    iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/osaki.icns"
    rm -rf "$ICONSET"
fi

cat > "$APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key>
    <string>osaki</string>
    <key>CFBundleDisplayName</key>
    <string>osaki</string>
    <key>CFBundleExecutable</key>
    <string>osaki</string>
    <key>CFBundleIdentifier</key>
    <string>local.osaki.game</string>
    <key>CFBundleVersion</key>
    <string>2</string>
    <key>CFBundleShortVersionString</key>
    <string>0.2</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleIconFile</key>
    <string>osaki.icns</string>
    <key>LSMinimumSystemVersion</key>
    <string>11.0</string>
    <key>NSHighResolutionCapable</key>
    <true/>
    <key>NSRequiresAquaSystemAppearance</key>
    <false/>
</dict>
</plist>
PLIST

echo "==> Ad-hoc code signing (required on Apple Silicon)"
codesign --force --deep --sign - "$APP" 2>/dev/null || \
    echo "NOTE: codesign not available — run this script on the Mac."

echo
echo "Build complete:"
echo "  $APP"
echo "Launch with:  ./scripts/launch-macos.sh"
echo "Or:           open $APP"
echo
echo "First launch may show a Gatekeeper warning (ad-hoc signed build)."
echo "Right-click the app and choose Open, or run: xattr -cr $APP"
