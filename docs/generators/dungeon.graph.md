# `dungeon.graph` — Graph dungeon

Rooms placed by rejection sampling, exact integer Delaunay, MST plus loops, then start / boss / key / treasure tags.

![dungeon.graph, seed 7](../img/dungeon.graph.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=dungeon.graph&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Graph = Delaunay MST + loops; boss at maximum distance from start; key reachable before the boss doors.

## Parameters
| Name | Domain |
|---|---|
| `rooms` | integer 4–64 |
| `w` | integer 32–512 |
| `h` | integer 32–512 |
| `min_size` | integer 2–32 |
| `max_size` | integer 2–32 |
| `loop_ratio` | integer 0–100 |

Knobs in one line: rooms 4–64, sizes, loop_ratio. Defaults and error codes: [`spec/ALGORITHMS.md` §9](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §9](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('dungeon.graph'))"]
  rng --> alg[Graph dungeon]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `boss_distance`, `dead_ends`, `edges`, `locked_edges`, `loops`, `mst_edges`, `rooms`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 4.3 | 0.29 |
| csharp | 257×257 | 5.9 | 0.39 |
| wasm-node | 257×257 | 4.1 | 0.27 |

## Try it
```bash
pgk gen --generator dungeon.graph --seed 7 --param rooms=14 --param w=64 --param h=48
```
