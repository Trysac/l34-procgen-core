# B2 — C++ core

Objective: the 13 generators in C++20 from the spec alone (independence experiment), pgk, tests.
Branch: `main`
Delivery: merged to main (300d392)
Runner: `ctest --test-dir cpp/build -j 2`

## Specs
- S1 spec/ALGORITHMS.md §1–§11
- S2 L34 §3 API C++ (value types, no exceptions on the generation path, no I/O)
- S3 L34 §7 tests (Catch2 3, properties, golden)

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | Library, CLI and C ABI from the spec only | S1, S2 | delegated | done (independent agent, 37 min) | 107b41e |
| T2 | Catch2 unit, property and golden tests | S3 | delegated | done (28 cases, 187 380 assertions) | d2a2740 |
| T3 | Confirm the 260 golden hashes | S1 | delegated | done (260/260 on first build) | 9aef8c1 |
| T4 | WASM build of the C ABI (wasm32-wasi reactor) | S2 | delegated | done (94.7 KB gzip) | 4af25b6 |
