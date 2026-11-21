# B3 — C# core

Objective: the 13 generators in C# (netstandard2.1 + net10.0) with pgk, tests and NuGet metadata.
Branch: `main`
Delivery: merged to main (3799acb)
Runner: `node tools/task.mjs test`

## Specs
- S1 spec/ALGORITHMS.md §1–§11
- S2 L34 §3 API C# (records, no reflection, 0 runtime deps)
- S3 L34 §7 tests (xUnit v3, FsCheck 3, coverage ≥ 90 %)

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | RNG, strict JSON reader, canonical writer, SHA-256 | S1 | inline | done | d6bd380 |
| T2 | Validation and result model | S1 | inline | done | d6bd380 |
| T3 | Six maze generators + braid | S1 | inline | done | d6bd380 |
| T4 | Cave, terrain, TD route, BSP, graph dungeon, WFC, floorplan | S1 | inline | done | d6bd380 |
| T5 | pgk CLI (gen, hash, check, hashes, render, bench, list) | S1, S2 | inline | done | 77b0945 |
| T6 | Unit, property (FsCheck) and golden tests | S3 | inline | done (329 tests, 96.8 % lines) | 77b0945 |
| T7 | NuGet package metadata (Trysac.Seedworks) | S2 | inline | done | 3eca989 |
| T9 | Fixes from the crossdiff findings F2-F4 | S1 | inline | done (334 tests) | e61f0a5 |
| T10 | Allocation and serialisation performance | S2 | inline | done | 6c03824 |
| T8 | Publish to NuGet.org | S2 | user | needs-miguel (NuGet API key; docs/handoff/miguel-checklist.md item 1) | |
