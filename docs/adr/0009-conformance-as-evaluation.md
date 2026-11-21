# ADR-0009 — "Evals" of a deterministic library = conformance evaluation

- Status: accepted · Date: 2026-11-20

## Context
The portfolio standard (§5.6, protocol §6) assumes an AI system with evals and an LLM gateway.
Seedworks calls no model at runtime.

## Decision
`make eval` is the conformance evaluation: the 260 golden cases on the three runtimes (C#,
C++ native, C++→WASM) plus a 100 000-request crossdiff; results go to `evidence/<date>/`. The
"baseline" is 260/260 and 0 disagreements; any regression fails. No LLM gateway, no budget
(nothing to spend); OWASP LLM risks do not apply and the threat model says so.

## Consequences
The quality numbers of the Hub card are conformance, invariants (FsCheck/Catch2 properties)
and performance — all measured.
