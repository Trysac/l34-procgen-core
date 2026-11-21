# ADR-0005 — A draw-by-draw normative algorithm spec (`spec/ALGORITHMS.md`)

- Status: accepted · Date: 2026-11-20

## Context
The family sheet (R4 §2–3) fixes the generators, invariants and RNG, but not the exact order of
random draws, tie-breaks, parameter defaults, error codes or the result shape. Two
implementations written from it would be "both correct" and never bit-identical.

## Decision
Write `spec/ALGORITHMS.md` before any code: every generator as numbered steps with each draw,
its bound and its order; integer-only arithmetic (Q16 smoothstep, u64 lerp, exact i64 incircle);
defaults and ranges; error codes; result shape, layer encodings and canonical hash. Where the
sheet left freedom, choices favour simple, explainable algorithms (e.g. brute-force exact
Delaunay for ≤ 64 rooms; Wilson iterating cells in index order; WFC with a trail and unique
arc-consistency fixpoint so the propagation order cannot matter).

Choices worth reviewing:
- `dungeon.graph` places rooms by rejection sampling (200 tries/room) instead of physics
  separation: deterministic and integer-only.
- `building.floorplan` uses a single hall spine with rooms laid along it: every room is reachable
  and stairs align by construction; richer layouts are a v2 candidate.
- `path.td_route` uses a budgeted DFS (100 000 expansions per attempt, 4 attempts) and returns
  `contradiction` when the constraints cannot be met.

## Consequences
The C++ implementation was written by an independent agent from this text only (it may run the
C# CLI as a black box). Every disagreement is either a code bug or a spec ambiguity; both are
logged (`cpp/SPEC-FINDINGS.md`, `devlog/errors.jsonl`).
