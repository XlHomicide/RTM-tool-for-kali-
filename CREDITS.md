# Credits

This project is a Linux port of an outfit-only subset of **Arise - RTM** by
**yAmethxst**, rebuilt on a cross-platform stack so it runs natively on Kali
Linux (or any Linux desktop) instead of Windows/.NET Framework/WinForms.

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

## Trademarks

Grand Theft Auto, GTA, Rockstar Games and PlayStation are trademarks of
their respective owners. This tool is not affiliated with or endorsed by
Rockstar Games, Take-Two Interactive or Sony.
