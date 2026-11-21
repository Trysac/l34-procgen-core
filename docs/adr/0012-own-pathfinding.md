# ADR-0012 — Connectivity checks without `u725`

- Status: accepted · Date: 2026-11-20

## Context
The ficha reuses `u725` (A* and flow fields) for route and connectivity validation. It is not
available as a dependency in this repository, and the generators only need unweighted BFS.

## Decision
Use plain BFS (FIFO, direction order N, E, S, W, ties to the lowest index) in both languages, as
specified in `spec/ALGORITHMS.md` §1.6. A* adds nothing on unit-cost grids.

## Consequences
No external dependency; the order of exploration is part of the spec, which is what the
determinism contract needs.
