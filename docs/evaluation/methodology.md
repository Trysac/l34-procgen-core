# Evaluation methodology (conformance)

Seedworks has no model at runtime, so "evaluation" means **conformance to the spec**
([ADR-0009](../adr/0009-conformance-as-evaluation.md)).

| Suite | Command | Baseline (must not regress) |
|---|---|---|
| Golden, C# | `pgk check spec/fixtures` | 260/260 |
| Golden, C++ native | `cpp/build/pgk check spec/fixtures` | 260/260 |
| Golden, C++→WASM (Node 22) | `node tools/wasm-golden.mjs …` | 260/260 |
| Crossdiff quick (every `make ci`) | 10 000 requests, random seed, 5 % hostile | 0 disagreements |
| Crossdiff large (`make eval`) | 100 000 requests, seed 20261120 | 0 disagreements |
| Properties | FsCheck (C#), Catch2 (C++) | all green |
| Uniformity | Wilson 3×3, χ² over 19 200 samples | χ² < 260 (df 191, p ≈ 0.001) |

Evidence: `evidence/<date>/eval-summary.json`, `evidence/<date>/crossdiff.json`. The fixture
hashes were **proposed** by the first implementation that passed its property bank (C#) and
**confirmed** by the second (C++), as R4 §5 prescribes.
