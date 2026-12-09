# Arise Outfit RTM — Linux

A native Kali Linux (or any Linux desktop) port of the **outfit editor** from
[Amethxst/Arise-RTM-GTAV-PS4](https://github.com/Amethxst/Arise-RTM-GTAV-PS4),
rebuilt from the original's source so it runs without Windows, Wine or a
Windows VM. It talks to a jailbroken PS4 the same way the original Windows
tool does — via GoldHEN's Payload Loader and the `ps4debug`/`ps4debug-NG`
wire protocol — and edits GTA V Online outfits in memory, live, on the
console. Nothing about vehicles, teleport, fast run, K/D, money, rank, stats
or a general mod menu is included: this build is outfit-only.

## Target configuration

| | |
|---|---|
| Console | PS4, jailbroken with [GoldHEN](https://github.com/GoldHEN/GoldHEN) |
| Firmware | 14.00 or 14.02 |
| Game | GTA V **1.57**, `CUSA00411` (EU) or `CUSA00419` (US) |
| Host | Linux (developed/tested on Ubuntu 24.04; targets Kali Linux) with .NET 8 |

This matches exactly what the original Arise RTM supports — see
[Compatibility](#compatibility-and-known-limitations) below for what has
and hasn't been verified against real hardware.

## Quick start

```bash
git clone <this repo>
cd RTM-tool-for-kali-
./build.sh            # restore, build, run the automated test suite
./build.sh publish    # also publish a self-contained linux-x64 build to ./publish
./run.sh              # launch the GUI (uses ./publish if present, else `dotnet run`)
```

Requires the .NET 8 SDK. On Kali/Debian/Ubuntu:

```bash
sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0
```

### Using it against a console

1. On the PS4: firmware 14.00/14.02, jailbroken with GoldHEN. In GoldHEN's
   **Server Settings**, enable **FTP** and **Payload Loader**.
2. Start GTA V, go online.
3. Run `./run.sh`, type the PS4's IP address, click **1. Connect PS4**
   (this sends `payload/ps4debug.bin` to GoldHEN's Payload Loader on port
   9090 if nothing is already listening on the ps4debug command port 744,
   then connects to it), then **2. Connect GTA V** (this finds `eboot.bin`,
   confirms the title ID and the 1.57 game patch via FTP, and attaches the
   outfit editor).
4. Pick an outfit slot on the left, edit its name and/or components in the
   middle, **Save name** / **Save components to selected slot**. Or paste /
   import a `.txt` outfit on the right and **Apply to selected slot**.

## What it does

- Reads and lists all 20 outfit slot names from the character currently
  loaded in the game.
- Edits every clothing component (Mask, Hair, Gloves, Legs, Bag, Shoes,
  Misc, Undershirt, Armor, Decals, Top) and prop (Hat, Glasses, Earring,
  Watches, Bracelets), each as a draw/texture index pair.
- Applies edits to the live character by writing directly to the game's
  memory over the ps4debug protocol — the same mechanism, same payload,
  same addresses as the original tool.
- Refreshes the slot list and components from the game on demand.
- Renames outfit slots (31-byte limit, exactly as the original enforces).
- Imports/exports outfits in the **same plain-text format** as the
  original Arise RTM (`name = ...`, `top = draw/tex`, ...) — see
  `profile/outfit_example.txt` — from pasted text or a `.txt` file, so
  outfits remain interchangeable with the original Windows tool.
- Adds a local, named **preset library** (save/load/rename/delete) on top
  of the in-game 20 slots, stored as the same text format under
  `~/.config/arise-outfit-rtm/presets/` — new in this port, but it doesn't
  touch the wire protocol, memory layout, or file format.
- Validates names (byte length) and draw/texture indices before writing
  anything to the game (see [`OutfitValidator`](src/AriseOutfitRtm.Core/Outfits/OutfitValidator.cs)).
- Refuses to attach to a console whose title ID or confirmed game version
  doesn't match what this build's offsets were written for.

## Architecture

```
src/
  AriseOutfitRtm.Core/       Cross-platform logic, no UI dependency
    Ps4Debug/PS4DBG.cs       ps4debug wire-protocol client (ported from jogolden/ps4debug "libdebug")
    Connection/PS4Connection.cs   GoldHEN payload-loader handoff, FTP version check (ported)
    Outfits/GTAOutfits.cs    Outfit slot/component memory read-write (ported from Apparel/GTAOutfits.cs)
    Outfits/OutfitOffsets.cs Loads profile/offsets.ini (ported from OutfitOffsets.cs)
    Outfits/OutfitImport.cs  Outfit text import/export format (ported from Apparel/OutfitImport.cs)
    Outfits/OutfitValidator.cs   New: range/length validation before any write
    Outfits/OutfitPresetStore.cs New: local named-preset library on disk
    GameCompat/GameCompatibility.cs  Title-ID/version safeguard (trimmed from GameProfile.cs)
    OutfitRtmSession.cs      Ties the above together (ported from MainForm's connect flow)
  AriseOutfitRtm.Gui/        Avalonia UI (replaces the original's WinForms UI)
  AriseOutfitRtm.Core.Tests/ xunit tests that don't need a PS4
profile/                     offsets.ini, game.ini, outfit_example.txt (ported game data)
payload/                     ps4debug.bin (ps4debug-NG v1.3.4, GPL-3.0) + provenance notes
THIRD_PARTY_LICENSES/        Full text of third-party licenses
```

**Why this split.** Arise RTM's non-UI code (`PS4Connection.cs`, `libdebug/`,
`Apparel/*.cs`, `GameProfile.cs`) is already plain C#/.NET with only
`System.Net.Sockets`/`System.IO` calls — nothing Windows-specific — so it
ports to .NET 8 on Linux almost unchanged. The only part that is genuinely
Windows-only is the UI (`System.Windows.Forms`), so that's the only part
rebuilt from scratch, using [Avalonia UI](https://avaloniaui.net/) (a
mature, MIT-licensed, cross-platform XAML UI framework with first-class
Linux support) instead of inventing a custom toolkit or reaching for
Wine/WinForms-on-Linux compatibility shims.

**What was deliberately left out**, because it belongs to Arise RTM's stat
engine and not to outfit editing: `StatEngine.cs`, `SignatureStore.cs`,
`HandlerKeys.cs`, `JenkinsHash.cs`, and `Options/*` (teleport, fast run,
K/D, the debug tab). Outfit reads/writes are plain process-memory
read/write against fixed offsets (`offsets.ini`) — they never call into the
game's native functions via RPC, so none of the stat-engine machinery,
including its function-signature preflight, is needed for outfits. See
[`docs/architecture notes`](#architecture) above and the doc-comments in
`GameCompatibility.cs` and `OutfitRtmSession.cs` for exactly what safeguard
was kept instead.

## Compatibility and known limitations

- **Verified in this environment:** the app builds and runs natively on
  Linux (.NET 8 + Avalonia), the GUI renders and responds correctly
  (checked headless via Xvfb), the profile/offsets files load correctly,
  and all 48 automated tests pass — covering outfit text import/export
  (round-trip, aliases, malformed input), `offsets.ini`/`game.ini` parsing
  against the actual shipped files, validation ranges, the local preset
  store, and PS4 connection error handling (closed port, invalid IP,
  not-connected calls) with nothing listening.
- **Not verified here, and should not be claimed as working until you
  verify it against your own console:** actually connecting to a real PS4,
  injecting/loading the payload via GoldHEN, reading a live character's
  outfit, and writing a change that is visible in-game. This development
  environment has no network path to a PS4 and no PS4 hardware attached,
  so the end-to-end hardware flow has not been exercised. The wire
  protocol, command IDs, packet layout, payload binary, and memory offsets
  are all taken unmodified from the source repositories (see
  [`CREDITS.md`](CREDITS.md)) rather than reimplemented from scratch, which
  is what makes this port's best chance of working out of the box — but
  "ported from a protocol spec and a working reference client" is not the
  same claim as "tested against hardware."
- **If something doesn't match your console:** the most likely causes, in
  order, are (1) GoldHEN's Payload Loader or FTP server not enabled in
  Server Settings, (2) a GTA V patch other than 1.57 (the app refuses to
  attach rather than write with mismatched offsets), or (3) a firmware
  ps4debug-NG doesn't patch correctly for — file an issue against
  [ps4debug-NG](https://github.com/Pharaoh2k/ps4debug-NG) for the latter,
  since that payload isn't this project's code.
- Only GTA V 1.57 (`CUSA00411`/`CUSA00419`) is supported, matching the
  upstream project; `profile/offsets.ini` and `profile/game.ini` would need
  a new `[x.xx]` section with correct offsets for any other patch, which
  this project does not have and will not invent.

## Dependencies

- [.NET 8 SDK](https://dotnet.microsoft.com/) (`dotnet-sdk-8.0`)
- [Avalonia UI](https://avaloniaui.net/) 11.1.x (`Avalonia`, `Avalonia.Desktop`,
  `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`) — MIT-licensed, fetched
  via NuGet at build time
- [xunit](https://xunit.net/) (test project only)
- A jailbroken PS4 with GoldHEN, reachable over the local network, to use
  any of this against a real console

## License

This project's own code is under the [MIT License](LICENSE). Substantial
logic is ported from Arise RTM (also MIT); its original copyright notice is
preserved verbatim in `THIRD_PARTY_LICENSES/Arise-RTM_MIT.txt` per its
license terms. The bundled payload (`payload/ps4debug.bin`) is GPL-3.0 and
keeps its own license (`THIRD_PARTY_LICENSES/ps4debug-NG_GPL-3.0.txt`); the
ps4debug client protocol it was ported from keeps its original author's
terms. See [`CREDITS.md`](CREDITS.md) for full attribution.

Grand Theft Auto, GTA, Rockstar Games and PlayStation are trademarks of
their respective owners. This tool is not affiliated with or endorsed by
Rockstar Games, Take-Two Interactive or Sony. Use at your own risk — this
reads and writes memory of GTA V Online's live process; modifying your
Online character this way is outside Rockstar's intended use of the game.
