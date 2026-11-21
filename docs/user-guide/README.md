# User guide

## 1. What Seedworks is
A library that turns a small JSON request (generator, seed, parameters) into a map: mazes,
caves, terrain, tower-defense routes, dungeons, WFC tilings and building floorplans. The same
request gives the same bytes in C#, C++ and the browser.

## 2. Who it is for
Game developers on Unity, Unreal or the web who need reproducible levels (shareable seeds, daily
challenges, replays, server-side validation), and tool programmers who want a small, tested core.

## 3. Requirements
C#: .NET 10 or Unity 6 (`netstandard2.1`). C++: a C++20 compiler (clang 17+, GCC 13+, MSVC 17.x).
Browser: any evergreen browser with WebAssembly.

## 4. Install
- NuGet: `dotnet add package Trysac.Seedworks` (after the first publish; see the handoff list).
- CMake: `FetchContent` or `add_subdirectory(cpp)` (docs/engine-integration.md).
- From source: `node tools/task.mjs setup && node tools/task.mjs build`.

## 5. First map in 30 seconds
Open the playground, keep `maze.wilson` and seed 42, press **Generate**. Or:
`pgk gen --generator maze.wilson --seed 42 --param w=31 --param h=31 -o maze.json` then
`pgk render maze.json -o maze.png`.

## 6. The request
`{"schema":"procgen-request.v1","generator":"dungeon.bsp","seed":"42","params":{"w":64}}`.
Seeds are decimal strings (0 … 18446744073709551615). Every parameter is optional; the result
echoes the parameters it used (`params`). Generators and parameters: docs/generators/.

## 7. The result
`status` (`ok`, `contradiction`, `invalid_params`), `grid` (layers encoded as RLE + Base64),
`graph` (rooms and edges), `placements` (building modules), `markers` (start, goal, boss…),
`stats`. Schema: `spec/schemas/procgen-result.v1.json`.

## 8. Errors
Bad requests never throw: you get `invalid_params` with a sorted list of `{param, code}` (`type`,
`range`, `odd`, `invalid`, `unknown`, `order`, `sum`, `json`, `depth`, `duplicate_key`,
`too_large`). Impossible constraints give `contradiction` (WFC without solution, TD route that
cannot meet its limits, rooms that do not fit).

## 9. The playground
Presets, generator, seed (🎲 for a random one), parameters generated from the schema, compare
two seeds side by side, **Verify hash** (module hash vs WebCrypto hash vs the golden fixture),
**Copy link** (the URL carries the request), export JSON and PNG, floor selector for buildings,
light/dark theme.

## 10. Verifying a map
`pgk hash result.json` prints the SHA-256 of the canonical form. Two machines agree on a world
when their hashes agree. `pgk check spec/fixtures` runs the 260 golden cases.

## 11. Performance and limits
Limits: grids up to 1025² (mazes, caves, terrain), 513² (BSP), 512² (graph), 128² (TD, WFC),
32² × 4 floors (buildings); requests ≤ 64 KB. Timings per generator: compare page and
`bench/results/latest.json`.

## 12. Troubleshooting
| Symptom | Cause | Fix |
|---|---|---|
| `invalid_params` with `w/odd` | maze sizes must be odd | use 31, 63, 255… |
| `contradiction` in `path.td_route` | min/max length or turns too tight for the grid | relax `max_turns` or `min_len` |
| `contradiction` in `wfc.tiled` | rules too strict, backtracks exhausted | raise `max_backtracks` or change the tileset |
| Different hash on another machine | a modified build or a different `spec_version` | compare `spec_version`; run `pgk check spec/fixtures` |
