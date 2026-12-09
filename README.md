# ENKISH GTA RTM

**ENKISH GTA RTM** is a native Kali Linux (or any Linux desktop) application
for working with **GTA V on a jailbroken PS4, Story Mode and Online**. It
talks to a jailbroken console the same way the original Windows RTM tools
do — via GoldHEN's Payload Loader and the `ps4debug`/`ps4debug-NG` wire
protocol — and otherwise edits **offline Story Mode save files** directly,
with no console connection required for that part. It began as a Linux port
of [Amethxst/Arise-RTM-GTAV-PS4](https://github.com/Amethxst/Arise-RTM-GTAV-PS4)'s
outfit editor and has since grown into a broader Story Mode toolset; see
[Credits](#credits-and-licences) for exactly what came from where.

This README documents what is actually implemented and tested today. Where
something is a placeholder, unfinished, or has not been verified against
real hardware, it says so explicitly rather than implying it works.

## Features

| Module | What it does |
|---|---|
| **Dashboard** | The app's default landing page: real connection/project state, tool cards with working Open buttons and availability, local README tutorial, GitHub issue support link, and first-time setup. The local profile has no account session; Downloads reports that no releases are published and Logout is disabled. See [Dashboard and first-time setup](#dashboard-and-first-time-setup) below. |
| **Outfit Studio** | Live GTA V **Online** outfit editing on a connected PS4 — reads/writes the 20 character outfit slots and every clothing component/prop directly in the game's memory. |
| **Vehicle Studio** | A local, offline notes keeper for your own vehicles (name, model/plate, colours, notes). Not connected to any console or memory address — there is no verified vehicle live-memory table to edit against. |
| **Arena Wars Name Editor** | Integrated Arena Workshop/name-editor workspace with local name validation, colour and size preview, reset and clipboard copy. Arena slot reading, occupied filtering, the 235 HUD-colour catalog, Arena-specific symbols/fonts, Character 1/2 targeting and console writes are unavailable until their game structures and mappings are verified; the interface does not invent slot data. |
| **Story Mode Studio** | Real, offline editing of a GTA V PS4 Story Mode **save file**: money & per-character ability stats, mission completion/order and the 100% checklist, weapons & inventory (all three protagonists), safehouse garages, hangars/docks/helipads, business ownership, collectibles, Ammu-Nation/wardrobe/Director Mode/Flight School unlocks, and all Strangers & Freaks missions. Includes save detection, automatic backups, and integrity validation. |
| **Memory Inspector** | A **read-only** live-memory research tool for a connected PS4 process: region listing, a live memory viewer with a data-type converter, snapshots and snapshot diffing, pointer-chain investigation, a watchlist, and an address-book/journal. It does not write to memory. |
| **Console Manager** | Saved IP/port shortcuts for your consoles, connection history, connection diagnostics (ps4debug port, GoldHEN Payload Loader port, running payload version), and an FTP browser over GoldHEN's FTP server. |
| **Payload Centre** | Manages the one real payload this app ships and uses, `payload/ps4debug.bin`, plus its local backups and upload history. It is **not** a payload build/development workspace — no PS4 homebrew SDK is available in this environment, so it cannot compile new payloads. |
| **Mod Menu Creator** | Designs a Story Mode mod-menu *project*: menu tree, appearance/themes, a reusable custom-function "Feature Builder", a documentation-only controller-mapping tab, and a Compatibility Manager — see [Mod Menu Development](#mod-menu-development) below for what "building" one actually produces. |

### Additional requested features audited

The following features were requested, but are not implemented in this source tree. They are listed here so the existing offline tools are not mistaken for live GTA Online editors:

| Feature | Status and missing source/data |
|---|---|
| Character 1 / Character 2 selector for live GTA Online tools | **Not implemented.** The live Outfit Studio edits the currently active in-game character. No character selection/detection implementation or verified selector mapping appears in this project's history. Story Mode save tools address Michael, Franklin and Trevor in the save format. |
| CEO & Property Names | **Not implemented.** JDM's README describes a Names tab, but its repository contains documentation and license files only; no editor source, property mapping or verified read/write implementation is available here. |
| GTA V texture/image browser | **Not implemented.** No game texture dictionaries or verified texture catalog are included. |
| Tattoo Editor | **Not implemented.** No verified tattoo catalog or character-specific live memory/save mapping is included. |
| Job Cloner | **Not implemented.** No source integration, supported publishing API or authorization flow is included. |
| GTA Online Garage Editor | **Not implemented.** Story Mode Studio can edit supported vehicles in offline save files; it does not read or write GTA Online garages. JDM's repository does not include its described garage-editor source. |
| Recovery Tool / online stats and unlocks | **Not implemented as a writer.** Memory Inspector is read-only. No account-stat or unlock writer is included. |
| Dashboard account profile and logout | **Not applicable to this desktop app.** The Dashboard identifies the local preferences profile; there is no user account or sign-in session, so Logout stays disabled. |

The JDM repository was cloned and its full history inspected. It contains `README.md`, `CHANGELOG.md`, credits and license files, but no application source files. No JDM code is claimed as integrated. The Amethxst source is MIT-licensed and the existing outfit/PS4 connection code in this project is already ported from it; see [CREDITS.md](CREDITS.md) and `THIRD_PARTY_LICENSES/Arise-RTM_MIT.txt`.

The official logo asset `src/AriseOutfitRtm.Gui/Assets/Branding/gta-rtm.png` is an unmodified copy of the supplied `/home/kali/Downloads/GTA-RTM.png`. The original Downloads file is left untouched. The asset is used in the app header, Dashboard and sidebar. Avalonia embeds it through the existing `Assets/**` resource rule, so it is available in development and published builds.

Only what is listed above exists. There is no separate Trainer Studio,
Character Studio, Weapon Studio, Plugin Manager or Developer Studio module —
if you're looking for one of those, the closest existing equivalent is noted
in the relevant section below.

### What's genuinely tested vs. what isn't

- **Tested by the automated suite (377/377 passing, no PS4 required):**
  outfit text import/export, `offsets.ini`/`game.ini` parsing, outfit
  validation ranges, the local outfit/vehicle note stores, PS4 connection
  error handling, every Story Mode save-editing feature in the table above
  (against real save-format parsing/encryption, not mocked data), the Memory
  Inspector's address-book/scanner/pointer/watchlist logic, the full Mod
  Menu Creator data model (projects, options, themes, custom functions,
  controller mapping, compatibility findings), and the Dashboard's local
  user-preferences store (first-run state, favourites/pins).
- **Not verified here, and should not be claimed as working until you verify
  it yourself:** actually connecting to a real PS4 and exercising the live
  parts (Outfit Studio's memory writes, Memory Inspector's live reads,
  Console Manager's diagnostics) end-to-end against hardware. This
  development environment has no PS4 attached, so only the wire-protocol and
  parsing logic has been exercised in isolation.
- **Explicitly unfinished, by design, not by oversight:** per-model vehicle
  body parts/liveries/suspension in Story Mode Studio (the upstream data
  table was never ported — `VehicleData.Find` always returns `null` and says
  so in its own doc comment); any Story Mode **live**-memory editing
  (world/weather/time/teleport/live character appearance) — Story Mode
  Studio only ever edits the offline save file, never live memory; and the
  PS4's own per-console save "keystone" layer (a save pulled straight off a
  console, rather than exported via its Back Up to USB feature or similar,
  needs Apollo/Save Mounter or equivalent first).

## Dashboard and first-time setup

The Dashboard is the default page on launch. It shows this session's real
connection status (PS4/GTA V, firmware, verified target) and current Mod
Menu Creator project — never simulated placeholder values — a row of
quick-launch buttons for every other module, an honest "Updates" box (this
build has no auto-update mechanism, and the box says so rather than
pretending to check), and a Recent activity panel that merges this app's
existing connection-history and payload-upload logs (not a separate,
newly-invented tracking system).

On the very first launch (no `preferences.json` yet in this app's config
folder), a first-time setup wizard opens automatically over the Dashboard.
It has six steps — Welcome, a read-only system check (OS/.NET runtime),
PS4 connection (reachability check and connect, reusing the exact same
connection code as the main toolbar), GTA V detection, a compatibility
summary, and Finish — and every step can be skipped. **Test reachability**
and **Connect now** run real network checks against the IP you enter; the
wizard never fabricates a result. Skipping or finishing the wizard marks
first-run as complete so it won't reappear automatically; **Run first-time
setup again**, on the Dashboard, reopens it any time.

Not yet built: Beginner/Advanced interface modes, global search,
favourites/pinning UI (the preferences file already has fields reserved for
this), contextual help tooltips, an automated diagnostics/repair centre,
autosave/crash recovery, notifications, and accessibility/theming options.
These are intentionally left out rather than half-implemented.

## Installation

**Supported OS:** Linux (developed/tested on Ubuntu 24.04; targets Kali
Linux). Windows/macOS are not supported — the original Windows-only parts of
Arise RTM were the reason this port exists.

**Dependencies:**

```bash
sudo apt-get update && sudo apt-get install -y dotnet-sdk-8.0
```

- [.NET 8 SDK](https://dotnet.microsoft.com/) (`dotnet-sdk-8.0`) — required.
- [Avalonia UI](https://avaloniaui.net/) 11.1.3 (`Avalonia`, `Avalonia.Desktop`,
  `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`) — MIT-licensed, fetched
  automatically via NuGet at build time, no manual install needed.
- [xunit](https://xunit.net/) 2.4.2 — test project only, fetched via NuGet.
- A jailbroken PS4 with [GoldHEN](https://github.com/GoldHEN/GoldHEN),
  reachable over the local network — only needed for Outfit Studio, Memory
  Inspector and Console Manager; Story Mode Studio and Mod Menu Creator work
  entirely offline.

**Installation and first run:**

```bash
git clone <this repo>
cd RTM-tool-for-kali-
./build.sh            # restore, build, run the automated test suite
./build.sh publish    # also publish a self-contained linux-x64 build to ./publish
./run.sh              # launch the GUI (uses ./publish if present, else `dotnet run`)
```

`./build.sh` alone restores and builds a Debug configuration and runs the
377-test suite — no PS4 required for this step, and it's the quickest way to
confirm your machine can build the app at all. `./build.sh publish` is
optional and only needed if you want a self-contained build that doesn't
need `dotnet` on `PATH` at launch time; `./run.sh` falls back to
`dotnet run` automatically if you skip it.

There is no separate installer package (`.deb`, `.AppImage`, etc.) today —
`./build.sh` / `./run.sh` are the installation and launch mechanism.

## PS4 connection

Only **Outfit Studio**, the **Memory Inspector** and **Console Manager**
need a console connection; **Story Mode Studio** and **Mod Menu Creator**
are entirely offline.

1. On the PS4: firmware **14.00 or 14.02**, jailbroken with
   [GoldHEN](https://github.com/GoldHEN/GoldHEN). In GoldHEN's **Server
   Settings**, enable **FTP** and **Payload Loader**.
2. Start GTA V, go online (only needed for Outfit Studio).
3. In the app, type the PS4's IP address, click **1. Connect PS4** — this
   sends `payload/ps4debug.bin` to GoldHEN's Payload Loader (port 9090 by
   default, configurable in Payload Centre) if nothing is already listening
   on the ps4debug command port **744**, then connects to it. Click
   **2. Connect GTA V** — this finds `eboot.bin`, confirms the title ID and
   game version via FTP (default port **2121**, configurable in Console
   Manager), and attaches Outfit Studio.
4. If something doesn't match your console, the most likely causes, in
   order, are: (1) GoldHEN's Payload Loader or FTP server not enabled in
   Server Settings; (2) a GTA V patch other than the one Outfit Studio is
   built against (see the compatibility table below — the app refuses to
   attach rather than write with mismatched offsets); or (3) a firmware
   `ps4debug-NG` doesn't patch correctly for — file an issue against
   [ps4debug-NG](https://github.com/Pharaoh2k/ps4debug-NG) for that, since
   that payload isn't this project's code.

**Supported GTA V version for live connection (Outfit Studio / Memory
Inspector):** only **1.57**, `CUSA00411` (EU) or `CUSA00419` (US), matching
the upstream Arise RTM project exactly. `profile/offsets.ini` and
`profile/game.ini` would need a new `[x.xx]` section with correctly
re-verified offsets for any other patch, which this project does not have
and will not invent.

**Story Mode Studio** reads/writes the save file's own format directly and
is not gated to a specific game-version/title-ID the way the live-memory
path is — but see the unfinished/unverified items listed above before
relying on it for anything you can't restore from a backup.

## Mod Menu Development

The Mod Menu Creator designs a **project** — it is this app's own JSON
format, not a running PS4 mod menu, and it says so throughout its own UI.

1. **Projects tab:** type a name, click **New**, then select it in the list
   to load it. **Save project** / **Duplicate...** / **Delete** /
   **Export...** / **Import...** manage it on disk.
2. **Menu tree:** add submenus under the root (or under a selected submenu),
   then use **Options in this menu** to add/duplicate/delete/reorder options
   within the selected menu.
3. **Option editor tab:** pick an option's **Type** (toggle, action,
   numeric, list, manual number input, text/info display, timer,
   multi-select, or a call into a custom function) and configure its
   label/description and, for numeric types, default/min/max/step, decimal
   places, prefix/suffix, and whether manual entry/controller adjustment is
   allowed.
4. **Appearance tab:** title/subtitle/header/footer text, colours, position,
   width, font, spacing and page size, with a live preview — this previews
   how the Menu Designer draws your layout **inside this app**, not a claim
   about how it would render in-game, because this project has no verified
   in-game menu renderer.
5. **Feature library tab:** bind an option to one of this app's own already-
   verified save/outfit actions.
6. **Functions tab (Feature Builder):** define reusable custom functions
   with parameters and a return type. A function only ever shows
   **(connected)** once you bind it to one of this app's Verified backend
   features in the **Backend feature** combo; until then it's an explicit
   **(placeholder)** you can still wire options to while designing.
7. **Action scripts tab:** build a sequence of calls into this app's own
   verified backend — ENKISH RTM's own automation format. This is **not**
   CSC/PRX/SPRX and never runs on the PS4 or inside GTA V itself.
8. **Controller tab:** records your intended button-mapping labels as plain
   text, written into the build output as documentation. There is no live
   PS4 controller-input API here — nothing here is wired to a real input
   device.
9. **Themes tab:** apply one of 4 built-in colour presets (incl. "ENKISH
   Default") to the Appearance tab instantly, or save your current
   Appearance colours as a new named theme for this project.
10. **Build & validate tab:** **Validate project** checks the project for
    errors/warnings and also surfaces the Compatibility Manager's findings
    (target game/version, known format/toolchain limitations) in the same
    results box. **Build package...** packages the project's own JSON data
    (menus, appearance, action scripts) into a reopenable project folder —
    it does **not** produce a PRX, SPRX or CSC file, because no verified PS4
    homebrew build toolchain (e.g. OpenOrbis) is available in this
    environment, and nothing here claims otherwise.

## Project structure

```
src/
  AriseOutfitRtm.Core/            Cross-platform logic, no UI dependency
    Ps4Debug/PS4DBG.cs            ps4debug wire-protocol client (ported from jogolden/ps4debug "libdebug")
    Connection/PS4Connection.cs   GoldHEN payload-loader handoff, FTP version check (ported)
    Outfits/                      Outfit Studio: memory read-write, offsets, import/export, presets, validation
    GameCompat/GameCompatibility.cs  Title-ID/version safeguard (trimmed from GameProfile.cs)
    StoryMode/                    Story Mode Studio: save detection, backups, integrity checks
    StoryMode/SaveFormat/         Save decrypt/encrypt, stat tables, weapons, garages, collectibles, etc. (ported, see Credits)
    MemoryInspector/               Memory Inspector: live viewer, scanner, pointer chains, watchlist, address book
    ModMenu/                      Mod Menu Creator: project model, editor, validator, packager, compatibility manager
    OutfitRtmSession.cs           Ties outfit-editing connection flow together (ported from MainForm's connect flow)
    Onboarding/                    Dashboard/wizard local preferences (first-run state, favourites/pins)
  AriseOutfitRtm.Gui/              Avalonia UI (replaces the original's WinForms UI)
  AriseOutfitRtm.Core.Tests/        xunit tests that don't need a PS4 (377 tests)
profile/                           offsets.ini, game.ini, outfit_example.txt (ported game data)
payload/                           ps4debug.bin (ps4debug-NG v1.3.4, GPL-3.0) + provenance notes
THIRD_PARTY_LICENSES/              Full text of every third-party license, plus a per-file porting notice
  NOTICE-StoryMode-SaveFormat.txt  Exact file-by-file breakdown of what Story Mode Studio ported from where
build.sh / run.sh                  Build+test / launch scripts (see Installation above)
```

**Why this split.** Arise RTM's non-UI code (`PS4Connection.cs`,
`libdebug/`, `Apparel/*.cs`, `GameProfile.cs`) is already plain C#/.NET with
only `System.Net.Sockets`/`System.IO` calls — nothing Windows-specific — so
it ports to .NET 8 on Linux almost unchanged. The only part that is
genuinely Windows-only is the UI (`System.Windows.Forms`), so that's the
only part rebuilt from scratch, using [Avalonia UI](https://avaloniaui.net/)
(a mature, MIT-licensed, cross-platform XAML UI framework with first-class
Linux support) instead of inventing a custom toolkit or reaching for
Wine/WinForms-on-Linux compatibility shims. Story Mode Studio's save-format
code is a second, separate port (from `gta5-decrypter` and `GtaVEditor`, see
[Credits](#credits-and-licences)) layered in afterwards, on top of — not
replacing — the original outfit-editing path.

**What was deliberately left out of Outfit Studio**, because it belongs to
Arise RTM's stat engine and not to outfit editing: `StatEngine.cs`,
`SignatureStore.cs`, `HandlerKeys.cs`, `JenkinsHash.cs`, and `Options/*`
(teleport, fast run, K/D, the debug tab). Outfit reads/writes are plain
process-memory read/write against fixed offsets (`offsets.ini`) — they never
call into the game's native functions via RPC, so none of the stat-engine
machinery, including its function-signature preflight, is needed for
outfits. See `GameCompatibility.cs` and `OutfitRtmSession.cs` doc comments
for exactly what safeguard was kept instead.

## Compatibility

| Capability | Status |
|---|---|
| Outfit Studio (GTA Online outfit live-memory read/write) | **Verified** — ported unmodified from a working reference client/payload; parsing and validation logic tested; **not yet exercised against real hardware in this environment** (no PS4 attached here — verify on your own console before relying on it). GTA V 1.57 (`CUSA00411`/`CUSA00419`) only. |
| Arena Wars Name Editor | **Interface/local preview only** — no verified Arena Workshop slot map, Arena name address/encoding, character targeting, HUD colour catalog or safe write method exists in this project; Apply is disabled and reload does not read memory. |
| Story Mode Studio save editing (money/stats, missions, weapons, garages, businesses, collectibles, unlocks, Strangers & Freaks) | **Verified** — real decrypt/encrypt and field-layout logic, tested against the actual save-format parsing/round-trip in the automated suite. Not gated to a specific game version. |
| Story Mode Studio: per-model vehicle parts/liveries/suspension | **Unsupported** — the required data table was never ported; look-ups always return nothing, by design. |
| Story Mode Studio: live-memory edits (world/weather/time/teleport/live character appearance) | **Unsupported** — no verified Story Mode live-memory address table exists at all; everything in Story Mode Studio is offline/save-file only. |
| PS4 console-native "keystone" save encryption | **Unsupported** — a save pulled directly off a console (rather than via Back Up to USB or similar) needs a tool like Apollo/Save Mounter first. |
| Memory Inspector (live reads, snapshots, pointer chains) | **Partially supported** — reads only, by design; parsing/analysis logic tested, live reads against real hardware **untested here**. |
| Console Manager (profiles, diagnostics, FTP browser) | **Partially supported** — logic tested in isolation; **untested against real hardware here**. |
| Payload Centre | **Verified** for what it actually does (managing/backing up the one real payload, `ps4debug.bin`); explicitly **not** a payload build workspace — no PS4 homebrew SDK available. |
| Mod Menu Creator project/data model, themes, Feature Builder, compatibility findings | **Verified** — fully covered by the automated test suite. |
| Mod Menu Creator "Build" producing a runnable PS4 artifact (PRX/SPRX/CSC) | **Unsupported** — no verified homebrew build toolchain is available in this environment; Build only ever produces this app's own JSON project package. |
| Mod Menu Creator controller-mapping binding to a real input device | **Unsupported** — there is no live PS4 controller-input API here; the Controller tab is documentation only. |

## Troubleshooting

- **"dotnet: command not found"** — install the SDK: `sudo apt-get install -y dotnet-sdk-8.0`. If you installed it manually rather than via `apt`, make sure its folder is on `PATH` (e.g. `export PATH="$HOME/.dotnet:$PATH"`).
- **Build fails with Avalonia/NuGet errors** — run `./build.sh` from a machine with internet access at least once; the Avalonia packages are fetched from NuGet on first restore and then cached.
- **GUI won't connect to the PS4 ("Connect PS4" fails)** — confirm GoldHEN's **Payload Loader** and **FTP** are both enabled in Server Settings, confirm the IP address, and confirm nothing else on the PS4 is already using the ps4debug command port (744).
- **"Connect GTA V" fails after "Connect PS4" succeeds** — the game isn't running/online yet, or the running game version isn't 1.57/`CUSA00411`/`CUSA00419` — the app refuses to attach on a mismatch rather than writing with wrong offsets.
- **Story Mode save won't load** — confirm it's a save exported via the console's own Back Up to USB feature (or an equivalent homebrew dump) containing an `sce_sys` folder, not a save still inside the console's own per-console keystone encryption, which isn't handled here.
- **A Mod Menu Creator "Build" doesn't produce a file I can run on PS4** — this is expected: Build only ever packages this app's own project JSON, because no verified PS4 homebrew build toolchain exists in this environment. See the compatibility table above.

## Credits and licences

This project's own code is under the [MIT License](LICENSE). Substantial
logic throughout is ported from third-party sources under their own
licenses (Arise RTM, ps4debug/ps4debug-NG, gta5-decrypter, GTA V Save
Editor) — their original copyright notices are preserved verbatim in
`THIRD_PARTY_LICENSES/`. See [`CREDITS.md`](CREDITS.md) for full,
per-component attribution, and
[`THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt`](THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt)
for an exact, per-file breakdown of Story Mode Studio's save-format code.
ENKISH did not independently develop the ported save-format, outfit-memory
or ps4debug-protocol logic; it is credited to its original authors
throughout.

Grand Theft Auto, GTA, Rockstar Games and PlayStation are trademarks of
their respective owners. This tool is not affiliated with or endorsed by
Rockstar Games, Take-Two Interactive or Sony. Use at your own risk — Outfit
Studio reads and writes memory of GTA V Online's live process, and Story
Mode Studio edits your save file directly (always back it up first); both
are outside Rockstar's intended use of the game.

## Contributing

This is currently a single-maintainer project without a public issue
tracker or CI pipeline. If you're working from a fork:

- **Bugs/feature requests:** open an issue (or a discussion, if issues
  aren't enabled) on your fork's hosting, describing the module affected,
  steps to reproduce, and — for anything PS4-connection-related — your
  firmware/GoldHEN/GTA V version.
- **Running tests:** `./build.sh` restores, builds and runs the full
  377-test suite; none of it needs a PS4. Run
  `dotnet test src/AriseOutfitRtm.Core.Tests/AriseOutfitRtm.Core.Tests.csproj`
  directly for faster iteration without rebuilding `./publish`.
- **Coding standards:** match the existing pattern in the module you're
  touching — in particular, every ported file carries a doc comment naming
  its upstream source and license; keep that practice for any further
  porting, and never claim a feature is "Supported"/"Verified" in a doc
  comment, this README or the UI itself without an automated test or
  real-hardware verification backing it up.
- **Extensions/community content:** there is no plugin or extension-loading
  system today; a Mod Menu Creator project is just this app's own JSON
  project folder, importable/exportable via the Projects tab's
  **Import...**/**Export...** buttons.

## Changelog

- **This update:** added a Dashboard (default landing page: real connection/
  project status, quick-launch buttons, merged recent-activity log) and a
  skippable six-step first-time setup wizard that auto-opens on first launch
  and reuses the existing PS4/GTA V connection code rather than duplicating
  it. New `Onboarding` local-preferences store, covered by 5 new tests
  (377 total).
- Extended Mod Menu Creator with a Feature Builder (custom
  reusable functions with explicit placeholder/connected status), 4 built-in
  theme presets plus saving your own, a documentation-only controller-
  mapping tab, and a Compatibility Manager whose findings surface in
  Build & Validate. Fixed a real Avalonia layout bug where a `ListBox` with
  an explicit `Height` inside a star-sized Grid row rendered neither the
  list nor its button. Rewrote this README and `CREDITS.md` to reflect the
  application's actual current scope (previously still described as the
  original outfit-only port).
- Added the Mod Menu Creator (menu tree, option editor, appearance, feature
  library, action scripts).
- Added Console Manager and Payload Centre.
- Added a read-only Memory Inspector for Story Mode address research.
- Integrated ENKISH GTA RTM branding and rebranded from "Arise Outfit RTM".
- Ported Story Mode Studio's save-file editing in stages: money & stats,
  mission completion/checklist, weapons & inventory, safehouse
  garages/hangars/docks/businesses, collectibles, Ammu-Nation/wardrobe/
  Director Mode/Flight School unlocks, and Strangers & Freaks — each with
  real decrypt/encrypt, never fabricated.
- Added Vehicle Studio (local notes only) and numeric component steppers.
- Initial Linux port of Arise RTM's outfit editor (`ab786ff`).
