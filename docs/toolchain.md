# Toolchain

| Platform | C# | C++ | WASM |
|---|---|---|---|
| Windows x64 (reference) | `.tools/dotnet` 10.0.404 | Zig 0.17.1 (`zig c++`, clang + libc++) via `cpp/cmake/zig-toolchain.cmake`, CMake 4.5.1, Ninja 1.13.2 | same Zig, `cpp/tools/build-wasm.sh` |
| Windows with Visual Studio | .NET 10 SDK | MSVC 17.x: `cmake -S cpp -B build -G "Visual Studio 17 2022"` (warnings `/W4`; untested, Linux/MSVC phase) | — |
| Linux / macOS | .NET 10 SDK | GCC 13+ or Clang 17+: `cmake -S cpp -B build -G Ninja -DCMAKE_BUILD_TYPE=Release` | Zig or wasi-sdk |

`node tools/task.mjs setup` installs the reference toolchain into `.tools/` with pinned checksums
([ADR-0002](adr/0002-project-local-toolchains.md)); on Linux/macOS it reports what it finds and
uses the system tools (not pinned).

As a dependency (`FetchContent`, `add_subdirectory`) the C++ project builds only the library:
tests are off unless it is the top-level project, and it sets no global flags.
