# B5 — WASM and playground

Objective: the C++ core in the browser with a playground that verifies hashes and shares seeds.
Branch: `main`
Delivery: web/dist (Cloudflare Pages when the domain exists)
Runner: `node tools/task.mjs e2e`

## Specs
- S1 L34 §3 playground: generator, params, seed, copy link, verify hash, compare, export JSON/PNG
- S2 L34 §2 WASM ≤ 300 KB gzip
- S3 protocol §5 UI: WCAG 2.2 AA, light/dark, Lighthouse ≥ 95

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | WASM build (wasm32-wasi reactor, C ABI) | S2 | delegated | done (94.7 KB gzip) | 4af25b6 |
| T2 | Playground (Vite + TS, canvas, URL state, verify hash, compare, exports) | S1, S3 | inline | done | b0397d4 |
| T3 | Compare page C# vs C++ vs WASM (live WASM bench) | S1 | inline | done | b0397d4 |
| T4 | Golden in Node through WASM (tools/wasm-golden.mjs) and Vitest | S2 | inline | done | b0397d4 |
| T5 | Playwright smoke (1 worker) | S1 | inline | done | 88eaec6 |
| T6 | Deploy to Cloudflare Pages at seedworks.<domain> | S1 | user | needs-miguel (domain + Cloudflare token; docs/handoff/miguel-checklist.md item 3) | |
