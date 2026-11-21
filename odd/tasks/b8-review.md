# B8 — Reviews and release

Objective: independent reviews, v1.0.0 tag, public repository, handoff to Miguel.
Branch: `main`
Delivery: tag v1.0.0 (pushed)
Runner: `node tools/task.mjs ci`

## Specs
- S1 protocol §9: three independent reviews (code, security, architecture + spec) in docs/reviews/
- S2 wave 2 §2.3: metadata gate, then public with MIT
- S3 L34 §14 step 8: Miguel's review (name, MIT decision, post text)

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | Code review (independent subagent) | S1 | delegated | done (all findings resolved, docs/reviews/) | 52899a3 |
| T2 | Security review (independent subagent) | S1 | delegated | done (all findings resolved, docs/reviews/) | 52899a3 |
| T3 | Architecture + spec review (independent subagent) | S1 | delegated | done (all findings resolved, docs/reviews/) | 52899a3 |
| T4 | Tag v1.0.0, CHANGELOG, make repository public | S2 | inline | done | |
| T5 | Review name, MIT decision and post text | S3 | user | needs-miguel (ADR-0006, ADR-0007, docs/pitch.md) | |
