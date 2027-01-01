# Changelog

All notable changes. Format: Keep a Changelog; versions: SemVer. The **spec version** (output
compatibility) is tracked separately in `spec/ALGORITHMS.md`.

## [Unreleased]
Spec, generators and golden hashes unchanged.
### Fixed
- `crossdiff.py` reports repo-relative paths; the local paths in `evidence/2026-11-21/crossdiff.json` are removed.
- `js-yaml` (development dependency) updated for GHSA-2xrw-5p2q-h55j.
### Added
- `evidence-paths` step in `lint` and `ci`: fails when publishable evidence contains a local machine path.

## [1.0.3] — 2026-11-22
Playground CSP only. Spec, generators, WASM and golden hashes unchanged.
### Fixed
- The playground CSP (`web/public/_headers`) allows Cloudflare Web Analytics, the cookieless beacon that Cloudflare
  Pages injects into every page: `script-src` adds `https://static.cloudflareinsights.com` and `connect-src` adds
  `https://cloudflareinsights.com`. Nothing else is loosened.

## [1.0.2] — 2026-11-22
Playground deployed. Spec, generators and golden hashes unchanged.
### Added
- Live playground at https://seedworks.josemiguelgomez.dev (Cloudflare Pages project `seedworks`),
  linked from `portfolio.yaml` and the repository homepage.

## [1.0.1] — 2026-11-21
UI/UX audit of the playground ([report](docs/reviews/ux-audit-2026-11-21.md)). Spec, generators
and golden hashes unchanged.
### Fixed
- Theme button name matches its text; the comparison table is a focusable region at phone width;
  e2e axe now includes `wcag21a` and a 375 px pass.
- Invalid seeds and parameters say what is wrong in the status line; ranges are visible in labels.
- No layout shift (CLS 0) on both pages; the saved theme applies before the first paint.
- 44 px targets for links, fields and buttons.
### Changed
- Result panel beside the map from 1280 px; line icon for the random seed; scroll to the result
  after Generate on phones; Hub cover and gallery in `portfolio.yaml`; README captures.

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

### Hardening after the independent reviews
- Errors sorted by UTF-8 bytes in both languages; one error code per parameter.
- `wfc.tiled` `max_backtracks` range 0–10 000; bounded C++ WFC queue; WASM max memory 256 MB.
- Optional request field `algo_version` (only "1" in spec 1.x).
- Playground engine in a Web Worker with a 10 s timeout; CSP and security headers.
- Linear-time Eller in both languages.

### Public API
- C#: `Procgen.Generate(GenRequest|string|byte[])`, `GenRequest`, `GenResult`,
  `Procgen.GeneratorIds`, `Procgen.SpecVersion`; typed facade `Maze`, `Maps`, `Levels`,
  `ResultLayers`.
- C++: `sw::generate`, `sw::hash_canonical`, generator ids, version constants; C ABI
  `sw_generate`, `sw_hash`, `sw_free`, `sw_alloc`, `sw_dealloc`.
