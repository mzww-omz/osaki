#!/usr/bin/env bash
# osaki — macOS launch script.
#
# Usage:
#   ./scripts/launch-macos.sh              # launch the bundled app (dist/osaki.app)
#   ./scripts/launch-macos.sh --raw        # launch the raw publish output instead
#
# Run ./scripts/build-macos-arm64.sh first.
set -euo pipefail
cd "$(dirname "$0")/.."

if [ "${1:-}" = "--raw" ]; then
    BIN=dist/osaki-macos-arm64/osaki
    if [ ! -x "$BIN" ]; then
        echo "ERROR: $BIN not found. Run ./scripts/build-macos-arm64.sh first."
        exit 1
    fi
    exec "$BIN" "$@"
fi

if [ -d dist/osaki.app ]; then
    open dist/osaki.app
else
    echo "ERROR: dist/osaki.app not found. Run ./scripts/build-macos-arm64.sh first."
    exit 1
fi
