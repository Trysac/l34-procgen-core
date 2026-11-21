# Changelog

All notable changes. Format: Keep a Changelog; versions: SemVer. The **spec version** (output
compatibility) is tracked separately in `spec/ALGORITHMS.md`.

## [1.0.0] — 2026-11-21
### Added
- Normative algorithm spec 1.0.0 (`spec/ALGORITHMS.md`), JSON Schemas for request and result,
  260 golden cases, 20 presets, 6 building programs, 3 original WFC tilesets.
- C# implementation (`Trysac.Seedworks`, netstandard2.1 + net10.0) of the 13 generators:
  `maze.backtracker`, `maze.prim`, `maze.kruskal`, `maze.wilson`, `maze.eller`,
  `maze.growing_tree`, `cave.cellular`, `terrain.fbm`, `path.td_route`, `dungeon.bsp`,
  `dungeon.graph`, `wfc.tiled`, `building.floorplan`.
- C++20 implementation (`seedworks` static library) of the same generators, C ABI, WASM build.
- `pgk` CLI in both languages with identical help and exit codes (`gen`, `hash`, `check`,
  `hashes`, `render`, `bench`, `list`).
- Crossdiff tool, fixture generator, docs generator, task runner (`make` targets), pre-push gate.
- Web playground (generator, parameters, seed, compare mode, verify hash, copy link, export JSON
  and PNG) and C# vs C++ vs WASM comparison page.
- Development log (`devlog/`) and generated development report.

### Public API
- C#: `Procgen.Generate(GenRequest|string|byte[])`, `GenRequest`, `GenResult`,
  `Procgen.GeneratorIds`, `Procgen.SpecVersion`.
- C++: `sw::generate`, `sw::hash_canonical`, generator ids, version constants; C ABI
  `sw_generate`, `sw_hash`, `sw_free`, `sw_alloc`, `sw_dealloc`.
