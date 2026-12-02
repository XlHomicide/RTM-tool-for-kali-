# Payload: ps4debug-NG

`ps4debug.bin` in this directory is copied byte-for-byte from the
[Amethxst/Arise-RTM-GTAV-PS4](https://github.com/Amethxst/Arise-RTM-GTAV-PS4)
repository, which ships it as the payload the original Windows tool sends to
the console. Per that repository's own `CREDITS.txt`, this file is
**ps4debug-NG v1.3.4** by OpenSourcerer (OSR), maintained by Pharaoh2k:
<https://github.com/Pharaoh2k/ps4debug-NG>, licensed **GPL-3.0** (full text in
`../THIRD_PARTY_LICENSES/ps4debug-NG_GPL-3.0.txt`). It is not part of this
project's own code and keeps its own license and copyright.

SHA-256: `8bfe0507972718e6078778c5f9c44d84293197c0547239ab4227bdb351299b3e`

This Linux port sends the exact same payload over the exact same transport
the original Windows tool uses, so payload/protocol compatibility with the
console is unchanged:

1. If nothing answers on TCP port 744 (the ps4debug command port) yet, the
   file is sent raw over TCP to port 9090 - GoldHEN's "Payload Loader" server.
   This requires **Payload Loader** to be enabled in GoldHEN's Server
   Settings on the console.
2. The app then connects to TCP port 744 and speaks the ps4debug wire
   protocol (magic `0xFFAABBCC`, the same command IDs as
   `jogolden/ps4debug`) to find the GTA V process and read/write its memory.

If you would rather build the payload yourself from source (e.g. for a
firmware not covered by this exact binary, though 14.00/14.02 - this
project's target - are both supported by v1.3.4), see
<https://github.com/Pharaoh2k/ps4debug-NG>'s own `build.sh` and replace this
file; the app only requires that the result still speaks the same wire
protocol on port 744, which any `ps4debug`/`ps4debug-NG` build does.
