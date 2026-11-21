# Threat model (STRIDE) — Seedworks 1.0

**Assets:** integrity of generated worlds (players and servers rely on "same seed, same world"),
availability of hosts that embed the library (game servers, browsers), the supply chain of the
published packages.

**Entry points:** request JSON through `Procgen.Generate`/`sw::generate`/`sw_generate`
(untrusted when it comes from players or URLs), `pgk` file arguments, the playground URL.

| STRIDE | Threat | Mitigation | Status |
|---|---|---|---|
| Spoofing | A client claims a map that was not generated from its seed | Servers regenerate and compare SHA-256 of the canonical result (docs/engine-integration.md) | by design |
| Tampering | A different library build silently changes outputs | 260 golden hashes in three runtimes, crossdiff, `spec_version`, deterministic C# build | `make ci` |
| Repudiation | — (no users, no state) | — | n/a |
| Information disclosure | The library reads files/env/network | Cores have no I/O; WASM gets inert WASI stubs (no fs, no clock, no random) | by design |
| Denial of service | Huge or deep JSON, 1025² grids, pathological WFC/TD searches | 64 KB request, depth 16, size limits, backtrack and expansion budgets, < 2 s per generator at the limit (bench) | tested |
| Denial of service | Parser crash on malformed UTF-8, surrogates, numbers | Own strict parser, hostile 5 % of crossdiff, unit tests; libFuzzer on Linux pending | partial (docker-phase) |
| Elevation of privilege | Memory corruption in C++ | Bounds-checked containers, no raw `new`, UBSan/ASan runs pending on Linux | docker-phase |

**Supply chain:** no runtime dependencies; toolchains pinned by checksum; NuGet package with
SourceLink and deterministic build; gitleaks in the pre-push gate; dependency audit in `make ci`.

**OWASP Top 10 for LLM applications 2026:** not applicable — Seedworks calls no model at
runtime ([ADR-0009](../adr/0009-conformance-as-evaluation.md)).
