#!/usr/bin/env bash
# osaki — Linux build script (used to verify the same workflow that the
# macOS script performs; produces a self-contained linux-x64 build).
#
#   ./scripts/build-linux.sh
#
# Output: dist/osaki-linux-x64/
set -euo pipefail
cd "$(dirname "$0")/.."

echo "==> Checking .NET SDK"
if ! command -v dotnet >/dev/null 2>&1; then
    echo "ERROR: dotnet not found. Install the .NET 10 SDK: https://dot.net/1"
    exit 1
fi
dotnet --version

echo "==> Publishing self-contained linux-x64 build"
dotnet publish osaki.Desktop/osaki.Desktop.csproj \
    -c Release \
    -r linux-x64 \
    --self-contained true \
    -p:PublishSingleFile=false \
    -o dist/osaki-linux-x64

echo
echo "Build complete: dist/osaki-linux-x64/osaki"
echo "Run with:      ./dist/osaki-linux-x64/osaki"
