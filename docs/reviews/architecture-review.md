# Architecture and spec review — independent subagent, 2026-11-20

**Verdict (before fixes):** conditional pass on the core contract (13 generators × 2
implementations, 260 golden cases in 3 runtimes, crossdiff 0); not ready to release.

| ID | Sev | Finding | Resolution |
|---|---|---|---|
| AR-1 | high | error ordering differs between C# and C++ | fixed (same as CR-1) |
| AR-2 | high | L34 §3 API shapes replaced by JSON-string APIs without an ADR | typed C# facade (`Maze.Wilson(w, h, seed)`, `Maps.*`, `Levels.*`, `ResultLayers.Decode`) and [ADR-0013](../adr/0013-json-as-api-and-typed-facade.md) for the rest |
| AR-3 | high | properties ran 30–60 seeds; the sheet asks 1 000 (CI) / 100 000 (nightly) | 1 000 seeds per property in both languages in `make ci`; `SW_PROPERTY_SEEDS` for nightly C++ runs; the 100 000 nightly is in the Linux phase |
| AR-4 | high | no benchmark results | `bench/results/<date>-*.json` and `latest.json` recorded; targets compared in `docs/evaluation/performance.md` |
| AR-5 | medium | manifest cites missing evidence; stale failing summary | evidence written to `evidence/2026-11-20/`; manifest points to existing files |
| AR-6 | medium | CMake misbehaves as a subproject; `docs/toolchain.md` missing | tests default to `PROJECT_IS_TOP_LEVEL`; no global flags; per-compiler warnings (MSVC `/W4`); doc added |
| AR-7 | medium | dropped controls: PublicApiAnalyzers, SourceLink, clang-tidy/format, `tl::expected`, `cpp/bench`, `cpp/fuzz` | SourceLink and snupkg enabled; the others in [ADR-0014](../adr/0014-quality-tooling-deltas.md) |
| AR-8 | low | `algo_version` promised but undefined | optional request field, only `"1"`, never echoed (spec §2.2 and §12, schema, both implementations, tests) |
| AR-9 | low | `tags` as an input parameter dropped silently | ADR-0014 |
| AR-10 | low | `spec/tilesets/` path; no `docs/runs/` | ADR-0014; `docs/runs/` added with the experiment record |
| AR-11 | low | recipe gaps; the "260/260" wording will break with new cases | recipe completed |
| AR-12 | low | "no exceptions" claim vs `catch(...)` in C++ | docs now say no exception crosses the public API and out-of-memory is reported |
| AR-13 | info | generator ids registered in 4 places | listed in the recipe |

Spec ambiguities 1–10 (error order vs JCS order, inclusive ranges of `straight`, Eller label
capture, roof `rot`, normalised `params` of nested values, branch initial state and
`branch_cells`, graph tags on the final edge set and cocircular Delaunay, WFC removal recorded on
the trail, `lattice` cast before multiplying, `bounded(0)`) are now written into
`spec/ALGORITHMS.md`. None changed an existing output: both implementations already behaved that
way (crossdiff 0).
