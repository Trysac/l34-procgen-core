# Code review — independent subagent, 2026-11-20

**Verdict (before fixes):** good shape; two verified C#/C++ disagreements on `invalid_params`
results must be fixed before calling the runtimes equivalent.

| ID | Sev | Finding | Resolution |
|---|---|---|---|
| CR-1 | high | C# sorted errors by UTF-16 code units, C++ by UTF-8 bytes; `params {"！":1,"😀":1}` gave different hashes | C# compares UTF-8 bytes (`Procgen.Utf8Compare`); spec §2.2 states it; case in `spec/fixtures/regressions.jsonl`; tests in both languages |
| CR-2 | high | `mix {"newest":200,"foo":1}`: C++ `[range,type]`, C# `[type]` | Spec: one code per parameter, type wins; C++ aligned; regression case and tests |
| CR-3 | medium | crossdiff never produced non-ASCII keys or compound errors | crossdiff mutates with non-BMP/odd keys, compound `mix`/`bands`/`rooms`/`tileset`, `algo_version`; regressions run first in every crossdiff |
| CR-4 | medium | `engine.ts` had no null/OOM/terminator checks and no `finally` | checks for 0 pointers, bounded scan, `try/finally`; the engine now runs in a Web Worker that is replaced after a trap |
| CR-5 | medium | C++ duplicate-key check was linear (40k keys: 5.2 s) | `std::set` per object; test with 40 000 keys |
| CR-6 | low | `pgk render` (C++) overflowed `w*h` on crafted results | bounds 1..1025 checked before arithmetic |
| CR-7 | low | a corrupt embedded tileset would run with empty domains | `std::abort()` if a built-in tileset fails to parse |
| CR-8 | low | C# public API with null and lone surrogates | `ArgumentNullException`; strict UTF-8 encoder gives `$/json` |
| CR-9 | low | `pgk check` (C#) crashed on a malformed line | per-line handling, counted as FAIL |
| CR-10 | low | crossdiff reused a stale report and wrote into `spec/` | stale report deleted first; candidates go to `evidence/local/crossdiff-found.jsonl` (deduplicated) |
| CR-11 | low | `bench.mjs` crashed when the C# CLI is missing | ids taken from any available CLI |
| CR-12 | low | dead code in C++ | removed |

Test gaps closed: C ABI round trip and null inputs, multi-error ordering, 64-tile tileset, limit
sizes in C++, many-key hashing. The browser OOM/trap path is handled by design (worker
replacement) and not by an automated test.
