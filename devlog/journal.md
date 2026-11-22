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
- 22:20–22:35 C# implementation of the 13 generators, strict JSON reader, canonical writer and
  `pgk` (gen/hash/check/hashes/render/bench/list). First smoke run: every generator ok; images
  rendered and inspected (maze, cave, terrain, TD route, BSP, graph dungeon, WFC, floorplan).
- Launched the C++ implementation in parallel (separate worktree `feat/cpp-core`) with the
  independence rule: the C++ side reads only `spec/` and may run the C# CLI as a black box.
  This is the experiment of the ficha (§11): which implementation reaches 260/260 first and how
  many crossdiff disagreements are spec errors.
- 22:40 C# tests: 67 → 329 (RNG vectors, strict JSON, validation codes, FsCheck invariants for
  every generator including a χ² uniformity test of Wilson on 3×3, 260 golden cases). Line
  coverage of the library 96.8 %.
- 22:45 Golden fixtures *proposed* by C#: 260 cases (13 × 4 sizes × 5 seeds) + 26 full results;
  `pgk check spec/fixtures` → 260/260 in 5.7 s. Crossdiff tool (C# vs C#, 10 000 requests) 15 s.
- 23:05 **Experiment result, part 1:** the C++ core, written by an independent agent from
  `spec/ALGORITHMS.md` only, matched **260/260 golden hashes on its first build**. The
  black-box comparison found 4 disagreements, none in a generator: 1 spec gap (contradiction
  stats of floorplans), 1 spec wording that C# had read wrongly (tileset of the wrong JSON type),
  2 C# CLI bugs (console encoding, crash on `--param w=1e1`). It also listed 10 places where the
  text needed a judgement call that both sides happened to make the same way; all are now
  written into the spec (no output change, still 1.0.0). See `cpp/SPEC-FINDINGS.md`.
- 23:25 Merged `feat/csharp-core` and `feat/cpp-core` into `main`; first full `make ci` green
  (16/16 steps, 373 tests, 1.9 min) after fixing the runner itself (format rules, test flags);
  pushed through the pre-push gate.
- 23:30–00:10 **Three independent reviews** (code, security, architecture + spec), read-only
  subagents. They found what the experiment had not: two C#/C++ disagreements on error results
  that crossdiff never generated (non-BMP keys, compound `mix` errors), a WFC denial of service
  (2 KB request → 2 GB of WASM memory), an out-of-bounds read in `pgk render`, a quadratic JSON
  path, and requirement gaps (typed API, 1 000-seed properties, benchmarks, `algo_version`).
  All fixed or justified (ADR-0013, ADR-0014); 10 spec ambiguities written into the text without
  changing any output. Lesson: differential testing is only as good as its input generator —
  reviews found the inputs it was missing, and they now live in `spec/fixtures/regressions.jsonl`.
- v1.0.3: Cloudflare Web Analytics enabled (cookieless, Miguel's decision). `web/public/_headers` allows the injected beacon (`script-src https://static.cloudflareinsights.com`) and its reports (`connect-src https://cloudflareinsights.com`). `node tools/task.mjs ci` green (16/16, 388 tests); `web` rebuilt with the released WASM (`cpp/build-wasm/seedworks.wasm`, same SHA-256 as the v1.0.2 dist, asset `seedworks-DxBlL4yX.wasm`) and redeployed.
