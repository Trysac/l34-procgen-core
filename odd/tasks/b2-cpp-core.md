# B2 — C++ core

Objective: the 13 generators in C++20 from the spec alone (independence experiment), pgk, tests.
Branch: `feat/cpp-core`
Delivery: merge to main after make ci
Runner: `ctest --test-dir cpp/build -j 2`

## Specs
- S1 spec/ALGORITHMS.md §1–§11
- S2 L34 §3 API C++ (value types, no exceptions on the generation path, no I/O)
- S3 L34 §7 tests (Catch2 3, properties, golden)

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | Library, CLI and C ABI from the spec only | S1, S2 | delegated | in-progress | |
| T2 | Catch2 unit, property and golden tests | S3 | delegated | in-progress | |
| T3 | Confirm the 260 golden hashes | S1 | delegated | in-progress | |
