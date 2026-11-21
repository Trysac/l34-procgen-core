# ADR-0002 — Project-local, pinned toolchains (no global installs)

- Status: accepted · Date: 2026-11-20

## Context
The build laptop (16 GB RAM, Windows 11) has no .NET SDK, no C/C++ compiler, no CMake and no
GNU make. The protocol (§3.5) forbids global installs that change the machine.

## Options
1. Install Visual Studio Build Tools, .NET and CMake globally — forbidden, heavy (≥ 6 GB).
2. Docker images — forbidden in this phase (§3.0).
3. **Pinned archives in `.tools/`**, verified by SHA-256/SHA-512, installed by
   `tools/bootstrap.mjs` (Node, already present).

## Decision
Option 3: .NET SDK 10.0.404, **Zig 0.17.1 as the C++ compiler** (`zig c++` = clang + libc++,
also targets `wasm32-wasi`), CMake 4.5.1, Ninja 1.13.2. Checksums are pinned in the script;
Ninja publishes no checksum file, so its SHA-256 was recorded at first download (trust on first
use, noted). Caches (`NUGET_PACKAGES`, `ZIG_*_CACHE_DIR`, `DOTNET_CLI_HOME`) also live in
`.tools/`, which is git-ignored. On Linux/macOS the system toolchains are used (GCC 13+/Clang 17+,
.NET 10).

## Consequences
- `node tools/task.mjs setup` reproduces the toolchain on any Windows x64 machine in minutes.
- The C++ compiler on Windows is clang (via Zig), not MSVC. MSVC `/analyze` and the
  GCC/Clang/MSVC × 3-OS matrix move to `odd/tasks/docker-phase.md` (needs Linux runners or
  Docker) — `revisable-por-miguel` only if MSVC support is a hard requirement for the Unreal kit.
