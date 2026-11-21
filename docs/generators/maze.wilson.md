# `maze.wilson` — Wilson (loop-erased random walks)

Samples uniformly among all spanning trees (verified with a χ² test on 3×3).

![maze.wilson, seed 7](../img/maze.wilson.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=maze.wilson&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Spanning tree at braid 0; uniform distribution.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 5–1025, odd |
| `h` | integer 5–1025, odd |
| `braid` | integer 0–100 |

Knobs in one line: w, h odd; braid. Defaults and error codes: [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §4](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('maze.wilson'))"]
  rng --> alg[Wilson (loop-erased random walks)]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `braided`, `cells`, `dead_ends`, `junctions`, `longest_path`, `passages`, `river_pct`, `straights`, `turns`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 48.5 | 3.20 |
| csharp | 257×257 | 56.0 | 3.70 |
| wasm-node | 257×257 | 66.3 | 4.38 |

## Try it
```bash
pgk gen --generator maze.wilson --seed 7 --param w=31 --param h=21
```
