# B7 — Docs, README, Hub and Resonar

Objective: everything a reader, a buyer or an agent needs, plus the portfolio manifests.
Branch: `main`
Delivery: merged to main
Runner: `node tools/task.mjs schemas`

## Specs
- S1 R4 §9: README (EN + ES), one article per generator, determinism, engine integration, recipes, CLAUDE/AGENTS
- S2 R4 §10: Hub card (portfolio.yaml), Resonar angles
- S3 protocol §4, §5: devlog, development report, ADRs, user guide, roadmap, pitch, threat model

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | ADRs 0001-0012 | S3 | inline | done | 3eca989 |
| T2 | 13 generator articles + images (tools/gen-docs) | S1 | inline | done | 3eca989 |
| T3 | determinism, engine integration, recipe, CLAUDE.md, AGENTS.md | S1 | inline | done | 3eca989 |
| T4 | User guide, roadmap, pitch, threat model, runbooks, legal | S3 | inline | done | c3be7bb |
| T5 | portfolio.yaml validated against the Hub schema | S2 | inline | done | c3be7bb |
| T6 | README EN + ES | S1 | inline | done | fa6ea21 |
| T7 | Development report generated from devlog | S3 | inline | pending | |
| T8 | Video "one recipe, one agent" (45 s) | S1 | user | needs-miguel (video phase F7 is postponed by the protocol) | |
| T9 | Resonar launch post (project-release.v1) | S2 | user | needs-miguel (review the draft in docs/pitch.md) | |
