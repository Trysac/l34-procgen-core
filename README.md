# Seedworks

**Same seed, same world — in C#, C++ and the browser.**

[![conformance](https://img.shields.io/badge/golden-260%2F260%20×%203%20runtimes-1f7a4d)](docs/evaluation/methodology.md)
[![crossdiff](https://img.shields.io/badge/crossdiff-0%20disagreements-1f7a4d)](evidence/)
[![local gate](https://img.shields.io/badge/make%20ci-green-1f7a4d)](devlog/ci.jsonl)
[![license](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[Leer en español](README.es.md) · [Playground](https://seedworks.example/ "pending deploy") ·
[Generators](docs/generators/README.md) · [Determinism contract](docs/determinism.md) ·
[C# vs C++ vs WASM](web/compare.html)

![Seedworks playground: terrain.fbm with its hash and stats](docs/img/preview.png)

<img src="docs/img/playground-desktop-dark.png" alt="Playground, dark theme, dungeon.graph" width="49%"> <img src="docs/img/compare-dark.png" alt="C# vs C++ vs WebAssembly comparison page" width="49%">

<img src="docs/img/playground-mobile-light.png" alt="Playground on a phone, light theme" width="24%"> <img src="docs/img/playground-mobile-dark.png" alt="Playground on a phone, dark theme" width="24%">

| ![maze.wilson](docs/img/maze.wilson.png) | ![dungeon.graph](docs/img/dungeon.graph.png) | ![terrain.fbm](docs/img/terrain.fbm.png) | ![wfc.tiled](docs/img/wfc.tiled.png) |
|---|---|---|---|
| `maze.wilson` | `dungeon.graph` | `terrain.fbm` | `wfc.tiled` (pipes) |

## The problem
A seed is a promise: *type 404 and you get this dungeon*. That promise breaks as soon as the map
is generated in more than one place — the Unity client, the C++ server, a web preview — because
each runtime has its own random generator, float rounding and container ordering. Seedworks
makes the promise checkable: a generation request produces **the same canonical bytes and the
same SHA-256** in every runtime.

## What it does
- **13 generators in 5 families:** mazes (`backtracker`, `prim`, `kruskal`, `wilson`, `eller`,
  `growing_tree`), `cave.cellular`, `terrain.fbm`, tower-defense routes (`path.td_route`),
  dungeons (`dungeon.bsp`, `dungeon.graph` with start/boss/key/treasure), `wfc.tiled`, and
  `building.floorplan` (module placements for multi-floor buildings).
- **Two implementations, one spec:** C# (`netstandard2.1` for Unity 6, `net10.0` for servers)
  and C++20, both following [`spec/ALGORITHMS.md`](spec/ALGORITHMS.md) draw by draw. The C++
  one was written by an independent agent from the text alone and matched 260/260 golden hashes
  on its first build ([findings](cpp/SPEC-FINDINGS.md)).
- **WebAssembly** build of the C++ core and a [playground](web/) with shareable URLs and a
  "verify hash" button.
- **`pgk` CLI**, identical in both languages: `gen`, `hash`, `check`, `hashes`, `render`,
  `bench`, `list`.
- *Video: coming soon.*

## Key metrics
<!-- metrics:start -->
| Metric | Value | Evidence |
|---|---|---|
| Golden cases (13 generators × 4 sizes × 5 seeds) | 260/260 in C#, C++ native and C++→WASM | `make golden`, `evidence/` |
| Crossdiff C# vs C++ | 0 disagreements in 100 013 random requests (5 % hostile) | `evidence/2026-11-21/crossdiff.json` |
| Tests | 397: C# 342 (xUnit + FsCheck, 1 000 seeds per property), C++ 35 Catch2 cases, web 11 Vitest + 9 Playwright (axe WCAG 2.2 AA) | `devlog/ci.jsonl` |
| Maze 1025² (C++ / C#) | 37–79 ms / 40–93 ms; WASM within 1.5× of native | [performance](docs/evaluation/performance.md) |
| WASM module | 261 KB raw, 94 KB gzip | `bench/results/latest.json` |
| Playground Lighthouse | 100 / 100 / 100 / 100 | `evidence/2026-11-21/lighthouse-*.json` |
| C# library line coverage | 96.4 % | `make test` |
| Runtime dependencies | 0 (C#: BCL only · C++: standard library only) | `THIRD_PARTY.md` |
<!-- metrics:end -->

## Architecture
```mermaid
flowchart LR
  spec["spec/<br/>ALGORITHMS.md · schemas · 260 golden"] --> cs["C# Trysac.Seedworks<br/>netstandard2.1 + net10.0"]
  spec --> cpp["C++20 seedworks"]
  cpp --> wasm["seedworks.wasm<br/>(wasm32-wasi, C ABI)"]
  cs & cpp --> pgk["pgk CLI ×2"] --> xd["crossdiff + golden check"]
  wasm --> web["playground · compare page"]
  cs --> unity["Unity (Trysac Kit R27-P01)"]
  cpp --> ue["Unreal (Trysac Kit R27-P09)"]
```
More: [C4 views](docs/architecture/README.md) · [ADRs](docs/adr/) ·
[engine integration](docs/engine-integration.md).

## Quick start
```bash
node tools/task.mjs setup          # pinned .NET 10, Zig (clang/libc++), CMake, Ninja into .tools/
node tools/task.mjs ci             # = make ci: build, tests, golden ×3, crossdiff, schemas, security
source tools/env.sh
csharp/src/Seedworks.Cli/bin/Release/net10.0/pgk gen --generator dungeon.graph --seed 404 -o d.json
csharp/src/Seedworks.Cli/bin/Release/net10.0/pgk render d.json -o d.png
cd web && npm run dev              # playground on http://127.0.0.1:23400
```

### C# (10 lines)
```csharp
using Seedworks;

var result = Procgen.Generate(new GenRequest("maze.wilson", 42, "{\"w\":31,\"h\":31}"));
Console.WriteLine(result.Status);  // ok
Console.WriteLine(result.Hash);    // same hash in C++ and in the browser
File.WriteAllText("maze.json", result.Json);
```

### C++ (10 lines)
```cpp
#include <seedworks/seedworks.hpp>
#include <iostream>

int main() {
    auto r = sw::generate(R"({"schema":"procgen-request.v1","generator":"maze.wilson","seed":"42","params":{"w":31,"h":31}})");
    std::cout << sw::status_name(r.status) << " " << sw::sha256_hex(r.json) << "\n";
}
```
Install: NuGet `Trysac.Seedworks` (publish pending) or CMake `FetchContent` with
`SOURCE_SUBDIR cpp` — see [engine integration](docs/engine-integration.md).

## Generators
| Id | Makes | Invariant (property-tested) |
|---|---|---|
| `maze.*` (6) | perfect or braided mazes | spanning tree at braid 0; Wilson uniform (χ²) |
| `cave.cellular` | caves | one connected region, solid border |
| `terrain.fbm` | heightmap + biomes | heights in [0, 65535], biome per cell |
| `path.td_route` | TD route, 1–3 spawns, build slots | route exists; length/turn limits; no self-contact |
| `dungeon.bsp` | rooms + corridors | all rooms reachable, no overlaps |
| `dungeon.graph` | room graph with tags | Delaunay MST + loops; boss farthest; key before boss |
| `wfc.tiled` | tile maps | every neighbour pair matches sockets, or `contradiction` |
| `building.floorplan` | modular building, 1–4 floors | rooms reachable, stairs aligned, windows exterior |

## How to verify

```sh
make setup   # pinned toolchains in .tools/ (dotnet 10.0.404, zig, cmake, ninja) + npm deps
make ci      # 16 steps: C# and C++ build/tests, 260 golden cases x3 runtimes, 10 000-request crossdiff,
             # schemas, web checks, gitleaks, dependency audit (about 3 to 7 min; builds the WASM if missing)
```

Result on 2026-12-16 (Windows, main PC): 16/16 steps ok, 388 tests, 0 failed. `manifest` is skipped when the
platform schema checkout is absent. The Linux/macOS/MSVC matrix and `make e2e` (Playwright) are not part of this gate.

## Security
Untrusted JSON is bounded (64 KB, depth 16, size limits, search budgets) and never throws; the
cores do no I/O. 5 % of every crossdiff run is hostile input. See [SECURITY.md](SECURITY.md) and
the [threat model](docs/security/threat-model.md).

## Evaluation
Conformance is the evaluation: golden ×3 runtimes, crossdiff (10 000 per `make ci`, 100 000 per
`make eval`), property tests, Wilson uniformity — [methodology](docs/evaluation/methodology.md).
How it was built (time, tokens, errors): [development report](docs/development-report.md).

## Roadmap
[docs/roadmap.md](docs/roadmap.md) — next: `maze.sidewinder` through the
[agent recipe](docs/recipes/add-generator.md), Linux/macOS matrix with sanitizers and fuzzing,
NuGet and playground publishing.

*The core is free; the editors, prefab placement and art are in the Trysac Kits for Unity and
Unreal.* MIT © José Miguel Gómez (Trysac).
