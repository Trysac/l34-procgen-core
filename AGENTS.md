# Seedworks (l34-procgen-core) — AGENTS.md (same content as CLAUDE.md)

Tracking: follow seguimiento-v2 (Trysac/00c-mirador/standard/seguimiento-v2.md).
Keep mirador.yaml, STATE.md and odd/tasks/*.md in that exact shape; update them in the same
commit that changes the state. Anything that needs Miguel is `needs-miguel`, never a note
inside `done`. No secrets or client data in these files.

## What this is
A deterministic procedural-generation library: 13 generators, implemented twice (C# in
`csharp/`, C++20 in `cpp/`) plus a WASM build of the C++ (`cpp/tools/build-wasm.sh`) used by the
playground in `web/`. **Same request → same bytes** in every runtime.

## Golden rules
1. `spec/ALGORITHMS.md` is normative. Change the spec first, then both implementations.
2. Any change to an existing output is a **major** spec version (keep `algo_version`).
3. No floating point, no hash-table iteration, no `System.Random`/`std::mt19937` in generation.
4. After touching a generator: `make golden` (260/260 ×3) and `make crossdiff` (0 disagreements).
5. Commits: conventional, English, no co-author or session lines (`.claude/settings.json`).
6. Laptop limits: parallelism ≤ 2 (`-m:2`, `-j 2`, `--maxWorkers=2`), no Docker, nothing left running.

## Commands (`make X` == `node tools/task.mjs X`)
`setup` · `doctor` · `build` · `test` · `golden` · `crossdiff` · `schemas` · `security` · `ci`
(pre-push gate) · `e2e` · `eval` · `bench` · `report` · `deploy`. Toolchains live in `.tools/`;
in a shell, `source tools/env.sh` first.

## Map
`spec/` schemas, fixtures, presets, tilesets, CLI help · `csharp/` library, `pgk` CLI, tests ·
`cpp/` library, CLI, tests, WASM · `web/` playground + compare page · `tools/` bootstrap, task
runner, crossdiff, fixtures, docs generator · `devlog/` how it was built · `docs/` everything else.
Recipes for agents: `docs/recipes/`.
