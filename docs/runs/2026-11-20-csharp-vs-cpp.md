# Run record — C# vs C++ from one spec (2026-11-20)

The factory experiment of L34 §11: the same normative spec implemented twice.

| | C# | C++ |
|---|---|---|
| Who | main engineer (agent) | independent agent; read `spec/` only, could run the C# CLI as a black box |
| Start → first full build | 22:20 → 22:33 (13 min, 13 generators) | 22:36 → ~23:00 (first CMake + libc++ build ≈ 2 min) |
| Golden 260 | **proposed** the hashes (after its property bank passed) | **confirmed** 260/260 on its first build |
| Disagreements found by the black-box comparison | — | 4: 1 spec gap (F1), 1 spec wording read wrongly by C# (F2), 2 C# CLI bugs (F3, F4) |
| Judgement calls the text did not settle | — | 10, all resolved identically by both sides |
| Later disagreements found by reviews (not by crossdiff) | 2 (error ordering of non-BMP keys; compound `mix` errors) | — |
| Tests at v1.0.0 | 342 xUnit/FsCheck | 35 Catch2 cases (≈ 190 000 assertions) |
| Wall-clock of the implementation agent | ≈ 2 h (including tooling, docs, playground) | 37 min |

**Reading (a):** C++ "reached 260/260" first in the sense that it never failed a golden case;
C# defined them. Every one of the 6 disagreements was a spec or CLI-contract question, none was a
generator bug. **Reading (b):** token cost per language is not separable inside one session;
the session total is in `devlog/sessions.jsonl` (ccusage), the C++ agent used ≈ 282 k tokens.

Sources: `cpp/SPEC-FINDINGS.md`, `docs/reviews/`, `devlog/`.
