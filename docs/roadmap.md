# Roadmap

| Horizon | Item | Why |
|---|---|---|
| Now (1.0) | 13 generators × C#/C++/WASM, golden 260, crossdiff, playground | the determinism contract, demonstrated |
| Next (1.1, minor) | `maze.sidewinder` via the agent recipe; inline building programs by name | exercises the add-generator recipe; minor = no output change |
| Next | Linux/macOS builds with GCC 13, Clang 18, MSVC 17 + ASan/UBSan + libFuzzer nightly | the full matrix of the ficha (needs Linux/Docker window) |
| Next | NuGet publish, GitHub Release with `pgk` binaries, playground on `seedworks.<domain>` | distribution (needs Miguel's accounts) |
| Later (2.0, major) | richer floorplans (corridors, multiple halls), Poisson-disk scatter, 3D voxels | v1 excludes them on purpose (R4 §11) |
| Later | Emscripten/embind build for consumers who want classes in JS | optional; the C ABI covers the playground |

## Portability
- C#: `netstandard2.1` runs on Unity 6 (Mono and IL2CPP: no reflection) and on .NET 10 servers.
- C++: standard C++20, no exceptions on the generation path, no I/O, no global state → embeddable
  in Unreal as a ThirdParty module, in Godot via GDExtension, in any engine with a C ABI.
- WASM: `wasm32-wasi` reactor with inert imports → browsers, Node, Deno, Cloudflare Workers.
