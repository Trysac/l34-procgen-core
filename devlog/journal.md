# Seedworks — development journal

## 2026-11-20
- 22:06 Cloned the planning and platform repos on the secondary laptop (16 GB RAM, no Docker).
- 22:07 Created `Trysac/l34-procgen-core` (private until §9, then public MIT).
- The laptop has no .NET SDK, no C/C++ compiler, no CMake and no `make`. Decision
  ([ADR-0002](../docs/adr/0002-project-local-toolchains.md)): pinned, checksum-verified
  toolchains in `.tools/` installed by `tools/bootstrap.mjs` (.NET SDK 10.0.404, Zig 0.17.1 as
  the clang/libc++ C++20 compiler, CMake 4.5.1, Ninja 1.13.2). Nothing global.
- First error (E001): GNU tar from Git Bash cannot extract `C:\...` paths; switched to bsdtar.
- Wrote `spec/ALGORITHMS.md`: the normative, draw-by-draw description of the 13 generators,
  the request validation and the canonical result. It is what makes the C# and C++
  implementations comparable (and the crossdiff meaningful).
