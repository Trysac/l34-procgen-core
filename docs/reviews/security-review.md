# Security review — independent subagent, 2026-11-20

**Verdict (before fixes):** parsers and DOM handling solid; not ready for untrusted input because a
2 KB `wfc.tiled` request with a random 41-tile custom tileset and `max_backtracks` 100 000 ran
2.6–4.7 s and grew WASM linear memory to 2 GB (it never shrinks); `pgk render` (C++) had an
out-of-bounds read.

| ID | Sev | Finding | Resolution | Measured after the fix |
|---|---|---|---|---|
| SR-1 | high | WFC work unbounded in practice | `max_backtracks` range 0–10 000 (spec, schema, both implementations) | same request with the cap: C# 0.8 s including process start, C++ 0.4 s, WASM 0.2 s |
| SR-2 | high | C++ lazy heap never pruned (772 MB native, 2 GB WASM) | heap rebuilt when larger than 4 × cells; WASM linked with `--max-memory` = 256 MB | WASM peak 22 MB on the same request |
| SR-3 | medium | URL request runs on the main thread at page load | engine in a Web Worker with a 10 s timeout; the worker is terminated (memory freed) on timeout or trap; both seeds guarded | build and Playwright smoke |
| SR-4 | medium | `pgk render` signed overflow and out-of-bounds read | bounds checked before arithmetic | crafted file rejected |
| SR-5 | low | C# `render` unvalidated | shape and bounds validated, errors give exit 1 | CLI tests |
| SR-6 | low | `npm audit --omit=dev` audited nothing | full `npm audit --audit-level=high` | `make ci` |
| SR-7 | low | no CSP or security headers | `web/public/_headers`: CSP with `wasm-unsafe-eval`, nosniff, no framing, COOP | — |
| SR-8 | low | no size cap on `sw_hash` / `pgk hash` | 16 MB cap in the C ABI and in the C# CLI | — |
| SR-9 | info | gitleaks allowlist too wide, `.env.*` not ignored | allowlist limited to generated JSON; `.env.*` ignored | `make security` |

Threat-model corrections applied (`docs/security/threat-model.md`): the DoS rows now cover memory
and the playground entry point; "bounds-checked containers" was removed and memory safety stays
*partial* until ASan/UBSan/libFuzzer run in the Linux phase; the dependency-audit and toolchain
pinning statements were made precise.
