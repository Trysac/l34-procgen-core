# B4 — Crossdiff and hash closure

Objective: C# and C++ agree on every request; golden hashes proposed by one, confirmed by the other.
Branch: `main`
Delivery: evidence/<date>/crossdiff.json
Runner: `node tools/task.mjs crossdiff`

## Specs
- S1 R4 §5 diff cruzado: 10 000 requests per change, shrink the first disagreement, save it as a case
- S2 R4 §5 golden: proposed by the first implementation, confirmed by the second

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | tools/crossdiff (pgk hashes, 5 % hostile input, shrinker) | S1 | inline | done | 77b0945 |
| T2 | `pgk hashes` in both CLIs | S1 | inline | done | 77b0945 |
| T3 | Confirm golden in C++ (260/260) | S2 | delegated | done | 9aef8c1 |
| T4 | Resolve findings F1-F4 and 10 clarifications in the spec | S1 | inline | done | e61f0a5 |
| T5 | Crossdiff in make ci (10 000) and make eval (100 000) | S1 | inline | done | b0397d4 |
