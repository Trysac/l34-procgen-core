# `maze.backtracker` — Recursive backtracker

Depth-first carving with an explicit stack: long, winding corridors and few dead ends.

![maze.backtracker, seed 7](../img/maze.backtracker.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=maze.backtracker&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Spanning tree at braid 0: passages = cells − 1, one connected region.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 5–1025, odd |
| `h` | integer 5–1025, odd |
| `braid` | integer 0–100 |

Knobs in one line: w, h odd; braid: chance (%) of opening each dead end. Defaults and error codes: [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('maze.backtracker'))"]
  rng --> alg[Recursive backtracker]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `braided`, `cells`, `dead_ends`, `junctions`, `longest_path`, `passages`, `river_pct`, `straights`, `turns`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 35.9 | 2.37 |
| csharp | 257×257 | 47.4 | 3.13 |
| wasm-node | 257×257 | 45.2 | 2.98 |

## Try it
```bash
pgk gen --generator maze.backtracker --seed 7 --param w=31 --param h=21
```
