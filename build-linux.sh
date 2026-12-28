#!/usr/bin/env bash
set -Eeuo pipefail

# Build a self-contained Linux version of VoidFunkin.
# Usage: bash ./build-linux.sh [runtime-id] [configuration]
# Example: bash ./build-linux.sh linux-x64 Release

ROOT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
cd "$ROOT_DIR"

RID="${1:-linux-x64}"
CONFIGURATION="${2:-Release}"
PROJECT="src/Voidstrap.Cross/Voidstrap.Cross.csproj"
OUTPUT_DIR="PublishedBuilds/$RID"

if [[ "$(uname -s)" != "Linux" ]]; then
    echo "This script builds Linux binaries and must be run on Linux." >&2
    exit 1
fi

if [[ ! -f "$PROJECT" ]]; then
    echo "Could not find $PROJECT. Run this script from a complete VoidFunkin checkout." >&2
    exit 1
fi

if ! command -v dotnet >/dev/null 2>&1; then
    echo "The .NET SDK is missing. Install the SDK version pinned in global.json, then retry." >&2
    exit 1
fi

missing_tools=()
for tool in git cargo gcc make; do
    command -v "$tool" >/dev/null 2>&1 || missing_tools+=("$tool")
done

if (("${#missing_tools[@]}" > 0)); then
    printf 'Missing build tools: %s\n' "${missing_tools[*]}" >&2
    echo "On Ubuntu/Debian, install native tools with: sudo apt-get install build-essential git" >&2
    echo "Install Rust/Cargo from https://rustup.rs/ and retry." >&2
    exit 1
fi

case "$RID" in
    linux-x64|linux-arm64) ;;
    *)
        echo "Unsupported runtime ID: $RID" >&2
        echo "Supported runtime IDs: linux-x64, linux-arm64" >&2
        exit 2
        ;;
esac

if [[ -f .gitmodules ]]; then
    echo "Checking Git submodules..."
    git submodule update --init --recursive
fi

echo "Building VoidFunkin for $RID ($CONFIGURATION)..."
dotnet publish "$PROJECT" \
    --configuration "$CONFIGURATION" \
    --runtime "$RID" \
    --self-contained true \
    --output "$OUTPUT_DIR" \
    -p:EnableWindowsTargeting=true

echo
echo "Build completed."
echo "Output directory: $OUTPUT_DIR"
if [[ -x "$OUTPUT_DIR/Voidstrap" ]]; then
    echo "Run it with: ./$OUTPUT_DIR/Voidstrap"
else
    echo "The publish output is ready; check the output directory for the app executable."
fi
