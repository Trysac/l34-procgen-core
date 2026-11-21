# ADR-0014 — Quality tooling and layout deltas from the sheets

- Status: accepted · Date: 2026-11-20

Items of L34/R4 that were replaced or postponed, with the reason (architecture review AR-7, AR-9,
AR-10).

| Sheet item | What was done instead | Why |
|---|---|---|
| `Microsoft.CodeAnalysis.PublicApiAnalyzers` | public API listed in `CHANGELOG.md` ("Public API") and protected by `TypedApiTests` | the public surface is 4 types + 4 static facades; analyzer files add churn for no extra signal at this size. Add when the surface grows (v1.1). |
| SourceLink / deterministic package (u610) | enabled: `PublishRepositoryUrl`, `EmbedUntrackedSources`, `snupkg`, `Deterministic` | — |
| clang-tidy / clang-format | compiler warnings (`-Wall -Wextra -Wshadow`, MSVC `/W4`) | Zig ships clang but not clang-tidy/clang-format; installing LLVM tools globally is forbidden (protocol §3.5). Moved to the Linux phase (`odd/tasks/docker-phase.md`). |
| ASan/UBSan, `/analyze`, libFuzzer (`cpp/fuzz/`) | hostile 5 % of crossdiff, regression file, bounded inputs | need Linux or MSVC; Linux phase |
| `tl::expected` in C++ | status enum + canonical JSON (ADR-0013) | no exceptions cross the API without it |
| `cpp/bench/`, BenchmarkDotNet | `pgk bench` in both CLIs, `tools/bench.mjs` | same parameters and method in every implementation, comparable numbers |
| `spec/fixtures/tilesets/` | `spec/tilesets/` | tilesets are inputs of the algorithm, not fixtures; compiled into both cores |
| `dungeon.graph` input `tags` | tags are outputs (`start`, `boss`, `key`, `treasure`) | R4 §2 lists the tags in the invariants (boss farthest, key before boss): they are computed, so making them inputs would allow contradictions |
| `docs/runs/` | `docs/runs/2026-11-20-csharp-vs-cpp.md` | — |
| 1 000 property seeds in CI / 100 000 nightly | 1 000 in `make ci` (both languages); `SW_PROPERTY_SEEDS=100000` nightly in the Linux phase | the 10-minute gate on a 16 GB laptop |
