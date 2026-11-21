# B1 — Executable spec

Objective: a normative spec that two independent implementations can follow to identical bytes.
Branch: `main`
Delivery: merged to main
Runner: `node tools/task.mjs schemas`

## Specs
- S1 R4 §2–§4: 13 generators, determinism contract, request/result schemas, CLI `pgk`
- S2 R4 §5–§6: 260 golden cases, tilesets, building programs, presets
- S3 L34 §3–§5: API shapes and contracts

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | Repository, pinned toolchains, devlog | S1 | inline | done | 0cf3259 |
| T2 | Normative algorithm spec (ALGORITHMS.md) | S1 | inline | done | 0cf3259 |
| T3 | WFC tilesets, building programs, presets | S2 | inline | done | 77b0945 |
| T4 | JSON Schemas request/result + validation script | S1, S3 | inline | done (315 documents valid) | b0397d4 |
| T5 | CLI help contract (spec/cli-help.txt) | S1 | inline | done | 77b0945 |
| T6 | Golden fixtures generator and 260 cases | S2 | inline | done (proposed by C#) | 77b0945 |
