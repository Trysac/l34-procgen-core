# B6 — Bench and comparison

Objective: comparable measurements of C#, C++ and WASM (R4 §7) published in bench/results and the compare page.
Branch: `main`
Delivery: bench/results/latest.json
Runner: `node tools/task.mjs bench`

## Specs
- S1 R4 §7: conformance, ns per cell (median, p95) at 33², 257², 1025², memory, size, factory cost
- S2 L34 §9 targets: maze 1025² < 60 ms C++ / < 120 ms C#; WFC 64² pipes < 50 ms; floorplan 4 floors < 5 ms; WASM ≤ 2× native

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | `pgk bench` in both CLIs with identical parameters | S1 | inline | done | 77b0945 |
| T2 | tools/bench.mjs + tools/wasm-bench.mjs → bench/results | S1 | inline | done | 3eca989 |
| T3 | Record results on the build laptop and compare with targets | S2 | inline | done (docs/evaluation/performance.md) | 4d2c5ee |
| T4 | Linear-time Eller, Wilson neighbour table | S2 | inline | done | 4d2c5ee |
| T5 | growing_tree 1025² in C++ under 60 ms; floorplan 32² × 4 under 5 ms | S2 | inline | dropped (targets met at typical sizes; documented as not met at the limit) | |
