# ADR-0003 — Own strict JSON reader in both languages (no nlohmann, no System.Text.Json)

- Status: accepted · Date: 2026-11-20

## Context
The ficha suggested `nlohmann/json` (C++) and `System.Text.Json` with source generation (C#).
But the determinism contract covers **errors too**: the same bad request must produce the same
`invalid_params` result (same first error) in C#, C++ and WASM. The two libraries differ on
duplicate keys (nlohmann keeps the last, STJ keeps both), on number classification
(`31.0`, `1e2`, integers beyond i64), on nesting limits and on invalid UTF-8.

## Decision
A small recursive-descent RFC 8259 reader with identical rules in both languages (spec §2.1):
depth ≤ 16 checked when entering a container, duplicate keys rejected right after the key,
integers = no fraction/exponent and fits i64, strict UTF-8, first failure wins. The canonical
writer (RFC 8785 restricted to integers) is also our own.

## Consequences
- 0 runtime dependencies in C# beyond the BCL (good for Unity/IL2CPP: no reflection at all) and
  0 in the C++ core; Catch2 is test-only.
- ~250 lines per language to maintain, covered by tests and by the crossdiff fuzzing of bad input.
