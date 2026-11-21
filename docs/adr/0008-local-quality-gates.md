# ADR-0008 — Local quality gates only; a Node task runner behind `make`

- Status: accepted · Date: 2026-11-20

## Context
The ficha planned a GitHub Actions matrix (3 OS × 4 compilers + WASM + crossdiff). The protocol
(§3.4) forbids workflows with automatic triggers (no minutes available) and requires `make ci`
locally with a pre-push hook. The build laptop has no GNU make.

## Decision
`tools/task.mjs` implements every target (setup, doctor, build, test, golden, crossdiff, lint,
schemas, security, ci, e2e, eval, bench, report, deploy) with Node only; the `Makefile` delegates
to it, so `make ci` and `node tools/task.mjs ci` are the same thing. `.githooks/pre-push` runs
the ci target. Every ci/e2e/eval run appends to `devlog/ci.jsonl`. No `.github/workflows/`.

## Consequences
- The multi-OS/multi-compiler matrix and sanitizers on Linux move to `odd/tasks/docker-phase.md`.
- Badges in the README point to local evidence (`evidence/`), not to CI services.
