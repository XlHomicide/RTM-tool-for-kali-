#!/usr/bin/env bash
# Reproducible build script for Arise Outfit RTM (Linux port), for Kali Linux
# or any Debian/Ubuntu-based distro with .NET 8 available.
#
# Usage:
#   ./build.sh            Restore, build (Debug) and run the test suite.
#   ./build.sh publish    Also publish a self-contained linux-x64 build to ./publish/
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"

if ! command -v dotnet >/dev/null 2>&1; then
    echo "dotnet SDK not found." >&2
    echo "On Kali/Debian/Ubuntu: sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0" >&2
    exit 1
fi

export AVALONIA_TELEMETRY_OPTOUT=1

echo "== Restoring =="
dotnet restore AriseOutfitRtm.sln

echo "== Building (Debug) =="
dotnet build AriseOutfitRtm.sln -c Debug --no-restore

echo "== Running tests (no PS4 required) =="
dotnet test src/AriseOutfitRtm.Core.Tests/AriseOutfitRtm.Core.Tests.csproj -c Debug --no-build

if [[ "${1:-}" == "publish" ]]; then
    echo "== Publishing self-contained linux-x64 build to ./publish =="
    rm -rf publish
    dotnet publish src/AriseOutfitRtm.Gui/AriseOutfitRtm.Gui.csproj \
        -c Release \
        -r linux-x64 \
        --self-contained true \
        -p:PublishSingleFile=false \
        -o publish

    echo "Done. Run with: ./run.sh"
fi

echo "== Build finished =="
