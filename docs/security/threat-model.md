# Threat model (STRIDE) — Seedworks 1.0

**Assets:** integrity of generated worlds (players and servers rely on "same seed, same world"),
availability of hosts that embed the library (game servers, browsers), the supply chain of the
published packages.

**Entry points:**
1. Request JSON through `Procgen.Generate`, `sw::generate`, the C ABI `sw_generate` (untrusted when
   it comes from players or URLs).
2. The public playground: the request lives in the URL and runs when the page loads, so a shared
   link is untrusted input for the visitor's browser.
3. `pgk` file arguments (`gen`, `hash`, `render`, `check`, `hashes`) and `sw_hash`.

| STRIDE | Threat | Mitigation | Status |
|---|---|---|---|
| Spoofing | A client claims a map that was not generated from its seed | servers regenerate and compare the SHA-256 of the canonical result (docs/engine-integration.md) | by design |
| Tampering | A different library build silently changes outputs | 260 golden hashes in three runtimes, crossdiff, regression file, `spec_version`, deterministic C# build | `make ci` |
| Repudiation | — (no users, no state) | — | n/a |
| Information disclosure | The library reads files, environment or network | cores have no I/O; WASM gets inert WASI stubs (no fs, clock or random) | by design |
| Information disclosure / clickjacking | The playground framed or injected | no `innerHTML`/`eval`; output through `textContent`; CSP and `frame-ancestors 'none'` in `web/public/_headers` | done |
| Denial of service (CPU) | Huge or deep JSON, 1025² grids, pathological WFC/TD searches | 64 KB request, depth 16, grid limits, `max_backtracks` ≤ 10 000, TD budget 100 000 expansions × 4 attempts; worst known hostile WFC request: C# 0.8 s, C++ 0.4 s, WASM 0.2 s | tested (security review SR-1) |
| Denial of service (memory) | Requests that grow memory without bound; WASM memory never shrinks | bounded C++ WFC heap; WASM `--max-memory` 256 MB; playground engine in a Web Worker terminated after 10 s or a trap, which frees its memory | tested (SR-2, SR-3) |
| Denial of service (tooling) | Huge files to `pgk hash`/`sw_hash`, crafted results to `pgk render` | 16 MB hash cap; render validates 1 ≤ w, h ≤ 1025 before arithmetic | done (SR-4, SR-5, SR-8) |
| Denial of service (parser) | Malformed UTF-8, surrogates, numbers, many keys | own strict parser in both languages, O(n log n) duplicate check, hostile 5 % of crossdiff, unit tests | done; libFuzzer pending (Linux phase) |
| Elevation of privilege | Memory corruption in C++ | value types and standard containers (unchecked `operator[]` in Release), bounds validated at entry points | **partial** until ASan/UBSan and libFuzzer run (`odd/tasks/docker-phase.md`) |

**Supply chain:** no runtime dependencies; Windows toolchains pinned by SHA-256/512 (on Linux/macOS
the system toolchain is used, not pinned); npm lockfile with integrity hashes, full `npm audit`
(dev dependencies included, they build the public site) and `dotnet list package --vulnerable`
in `make ci`; NuGet package with SourceLink and a deterministic build; gitleaks in the pre-push
gate.

**OWASP Top 10 for LLM applications 2026:** not applicable — Seedworks calls no model at runtime
([ADR-0009](../adr/0009-conformance-as-evaluation.md)).

Independent review: [docs/reviews/security-review.md](../reviews/security-review.md).
