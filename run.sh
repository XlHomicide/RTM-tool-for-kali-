#!/usr/bin/env bash
# Launcher: runs the published self-contained build if present (./build.sh publish),
# otherwise falls back to `dotnet run` from source (requires the .NET 8 SDK).
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
export AVALONIA_TELEMETRY_OPTOUT=1

if [[ -x "publish/AriseOutfitRtm.Gui" ]]; then
    exec ./publish/AriseOutfitRtm.Gui "$@"
fi

if ! command -v dotnet >/dev/null 2>&1; then
    echo "No published build found in ./publish, and the dotnet SDK is not installed." >&2
    echo "On Kali/Debian/Ubuntu: sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0" >&2
    echo "Or run ./build.sh publish once the SDK is installed to create a self-contained build." >&2
    exit 1
fi

echo "No published build found in ./publish - running from source (dotnet run)." >&2
exec dotnet run --project src/AriseOutfitRtm.Gui/AriseOutfitRtm.Gui.csproj -c Release -- "$@"
