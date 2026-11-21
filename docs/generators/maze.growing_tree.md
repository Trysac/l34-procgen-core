# `maze.growing_tree` — Growing tree

Generalises backtracker and Prim: `mix` picks the newest, a random or the oldest active cell.

![maze.growing_tree, seed 7](../img/maze.growing_tree.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=maze.growing_tree&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Spanning tree at braid 0.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 5–1025, odd |
| `h` | integer 5–1025, odd |
| `braid` | integer 0–100 |
| `mix` | object |

Knobs in one line: w, h odd; braid; mix {newest, random, oldest} adding up to 100. Defaults and error codes: [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('maze.growing_tree'))"]
  rng --> alg[Growing tree]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `braided`, `cells`, `dead_ends`, `junctions`, `longest_path`, `passages`, `river_pct`, `straights`, `turns`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 66.0 | 4.36 |
| csharp | 257×257 | 80.3 | 5.31 |
| wasm-node | 257×257 | 79.9 | 5.28 |

## Try it
```bash
pgk gen --generator maze.growing_tree --seed 7 --param w=31 --param h=21 --param mix={"newest":50,"random":50,"oldest":0}
```
