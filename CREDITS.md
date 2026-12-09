# Credits

This project, **ENKISH GTA RTM**, began as a Linux port of an outfit-only
subset of **Arise - RTM** by **yAmethxst**, rebuilt on a cross-platform stack
so it runs natively on Kali Linux (or any Linux desktop) instead of
Windows/.NET Framework/WinForms. It has since grown into a broader GTA V PS4
Story Mode toolset (Story Mode Studio's save editing, the Memory Inspector,
Console Manager, Payload Centre and Mod Menu Creator); the sources below are
credited for exactly the parts each one contributed.

## Original tool

- **Arise - RTM** by yAmethxst — <https://github.com/Amethxst/Arise-RTM-GTAV-PS4>
  ([X](https://x.com/yAmethxst) · [Discord](https://amethxst.dev/discord)).
  MIT License; its original copyright notice is preserved verbatim in
  `THIRD_PARTY_LICENSES/Arise-RTM_MIT.txt` since this repository's own
  `LICENSE` covers this port's own new code.
  The outfit memory layout (`profile/offsets.ini`), the outfit text format
  (`profile/outfit_example.txt`, `OutfitImport.cs`), the title-ID/version
  safeguard, and the ps4debug command sequence used here are all ported
  from this repository's source.

## Third-party components reused here

- **ps4debug-NG** by OpenSourcerer (OSR), maintained by Pharaoh2k —
  <https://github.com/Pharaoh2k/ps4debug-NG>. `payload/ps4debug.bin` is
  v1.3.4 of this payload (the same binary Arise RTM ships), licensed
  **GPL-3.0** (full text: `THIRD_PARTY_LICENSES/ps4debug-NG_GPL-3.0.txt`).
  Its own credits: "Special thanks to golden, Ctn, SiSTRo, DeathRGH &
  Pharaoh2k".
- **ps4debug** ("libdebug") by golden (jogolden) —
  <https://github.com/jogolden/ps4debug>. The wire protocol implemented in
  `src/AriseOutfitRtm.Core/Ps4Debug/PS4DBG.cs` (magic, command IDs, packet
  framing) is ported from this client library. The upstream repository
  does not state a license for it; it keeps its original author's terms.
- **GoldHEN** by SiSTRo — <https://ko-fi.com/sistro/shop>. The PS4 homebrew
  enabler this tool needs on the console (its Payload Loader on port 9090
  and FTP server).
- **gta5-decrypter** by Bucanero — <https://github.com/bucanero/save-decrypters/tree/master/gta5-decrypter>.
  **GPL-3.0** (full text: `THIRD_PARTY_LICENSES/gta5-decrypter_GPL-3.0.txt`).
  The AES-256-ECB key/algorithm and PS4 outer-header layout (checksum,
  0x114-byte header) used to decrypt/encrypt a GTA V PS4 Story Mode save are
  taken from this source.
- **GTA V Save Editor** by nikankad — <https://github.com/nikankad/GtaVEditor>.
  **Apache License 2.0** (full text:
  `THIRD_PARTY_LICENSES/GtaVEditor_Apache-2.0.txt`). The decrypted save body's
  block-container format, the RAGE PSO tree parser, the per-character stat
  catalog, and the story missions/checklist/weapons/garages/businesses/
  collectibles/unlocks/Strangers & Freaks table layouts used by Story Mode
  Studio are ported from this source (targeting GTA V's PC save format; the
  PS4 outer header/key above were combined with it per public research that
  PC and PS4/PS5 saves share the same inner body). See
  `THIRD_PARTY_LICENSES/NOTICE-StoryMode-SaveFormat.txt` for the exact,
  per-file breakdown of what was ported from where.

## This Linux port

- Core logic (PS4 connection, ps4debug client, outfit read/write, outfit
  text import/export, title-ID/version safeguard) ported from the above to
  plain, cross-platform C#/.NET 8 — no Windows API or WinForms dependency.
- GUI rebuilt from scratch with [Avalonia UI](https://avaloniaui.net/)
  (MIT-licensed), replacing the original's WinForms interface. No code was
  copied from Avalonia; it is used only as a NuGet-referenced framework.
- Local outfit preset library (`OutfitPresetStore`) and input validation
  (`OutfitValidator`) are new, added for this port; they do not change the
  outfit memory layout, file format, or wire protocol.
- Vehicle Studio, the Memory Inspector, Console Manager, Payload Centre,
  Mod Menu Creator (including its Feature Builder, theme presets,
  controller-mapping documentation and Compatibility Manager) are this
  project's own new code, built on top of the ported PS4 connection and
  save-format work above rather than replacing it. The orchestration/glue
  code in `src/AriseOutfitRtm.Core/StoryMode/` (e.g. `GtaVPs4SaveDocument.cs`,
  `SaveErrors.cs`) that is not covered by the per-file attribution comments
  described in `NOTICE-StoryMode-SaveFormat.txt` is likewise this project's
  own.
- The Arena Wars Name Editor workspace is this project's own UI code. Its
  local draft and preview controls do not use a verified Arena memory map;
  no vehicle slots or name writes are claimed to work.
- `src/AriseOutfitRtm.Gui/Assets/Branding/gta-rtm.png` is an unmodified copy
  of the project's supplied ENKISH logo in Downloads. The source file is
  retained there unchanged.
- The public JDM_RTM repository by `jdmdrlft` was inspected, including its
  commit history. It contains README/changelog/credits/license material but
  no application source files, so no JDM implementation is copied or claimed
  here. Its README is a feature description, not the source implementation.

## Trademarks

Grand Theft Auto, GTA, Rockstar Games and PlayStation are trademarks of
their respective owners. This tool is not affiliated with or endorsed by
Rockstar Games, Take-Two Interactive or Sony.
