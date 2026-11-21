# Engine integration

The core is engine-agnostic: it returns **data** (grids, graphs, markers, module placements).
Engines turn that data into worlds. *The core is free; the editor and the art are in the kits.*

| | Seedworks core (this repo, MIT) | Trysac Kits (paid) |
|---|---|---|
| Unity | `Trysac.Seedworks` DLL (`netstandard2.1`) | `com.trysac.kits.procgen` (R27-P01): editor windows, prefab/tile placement, previews, TD Kit demo |
| Unreal | C++20 static library (`seedworks`) | `TKProcGen` plugin (R27-P09): PCG nodes, decoration, Roguelike C++ Kit demo |
| Web | WASM module + TS wrapper | — |

## Unity (6.x)
1. Build `dotnet build csharp/src/Seedworks -c Release -f netstandard2.1` (or download the NuGet
   package and take `lib/netstandard2.1/Seedworks.dll`).
2. Copy the DLL to `Assets/Plugins/Seedworks/`. No `MonoBehaviour`, no reflection (IL2CPP-safe),
   no dependency beyond the BCL.
3. Use it:
```csharp
using Seedworks;
var r = Procgen.Generate(new GenRequest("dungeon.graph", seed: 404, Params: "{\"rooms\":16}"));
if (r.IsOk) { var json = r.Json; /* parse with your JSON lib or JsonUtility-compatible DTOs */ }
```
4. Map the data: `grid.layers.tiles` → Tilemap or prefab grid; `graph.nodes` → room prefabs;
   `markers` → spawn points; `placements` (floorplan) → modular kit pieces with `rot × 90°`.

## Unreal (5.x) as a ThirdParty module
1. Build the static library for your platform (`cmake -S cpp -B build -DSEEDWORKS_BUILD_TESTS=OFF`,
   MSVC 17.x or clang; see `docs/toolchain.md`), or add `cpp/` with `add_subdirectory`.
2. Create `Source/ThirdParty/Seedworks/Seedworks.Build.cs` (`Type = ModuleType.External`,
   `PublicIncludePaths` → `cpp/include`, `PublicAdditionalLibraries` → the `.lib`/`.a`).
3. Call `sw::generate(json)`: no exception crosses the API (bad input gives `invalid_params`;
   out-of-memory is caught and reported), the core does no I/O and has no global state, so it is
   safe on any thread (one call = one independent stream).
4. Feed placements to PCG or to an ISM per module type. No UE code lives in this repository.

## CMake `FetchContent`
```cmake
include(FetchContent)
FetchContent_Declare(seedworks GIT_REPOSITORY https://github.com/Trysac/l34-procgen-core GIT_TAG v1.0.0 SOURCE_SUBDIR cpp)
set(SEEDWORKS_BUILD_TESTS OFF)
FetchContent_MakeAvailable(seedworks)
target_link_libraries(my_game PRIVATE seedworks)
```

## Multiplayer, daily challenges and replays
Send the request (≤ 64 KB, usually ~100 bytes), not the map. A server can validate a client's map
by re-generating it and comparing the SHA-256 of the canonical result.
