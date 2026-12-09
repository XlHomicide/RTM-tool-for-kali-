#!/usr/bin/env bash
# Launcher: runs the published self-contained build if present (./build.sh publish),
# otherwise falls back to `dotnet run` from source (requires the .NET 8 SDK).
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")"
export AVALONIA_TELEMETRY_OPTOUT=1

if [[ -x "publish/AriseOutfitRtm.Gui" ]]; then
    exec ./publish/AriseOutfitRtm.Gui "$@"
fi

echo "No published build found in ./publish - running from source (dotnet run)." >&2
exec dotnet run --project src/AriseOutfitRtm.Gui/AriseOutfitRtm.Gui.csproj -c Release -- "$@"
