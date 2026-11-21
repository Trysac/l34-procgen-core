# `dungeon.bsp` — BSP dungeon

Binary space partition into leaves, one room per leaf, siblings joined by L-shaped or straight corridors.

![dungeon.bsp, seed 7](../img/dungeon.bsp.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=dungeon.bsp&seed=7`.*

## Invariants (checked by property tests in C# and C++)
All rooms reachable; no overlaps.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 16–513 |
| `h` | integer 16–513 |
| `min_room` | integer 3–32 |
| `max_depth` | integer 1–10 |
| `corridor` | `L` \| `straight` |

Knobs in one line: min_room, max_depth, corridor L|straight. Defaults and error codes: [`spec/ALGORITHMS.md` §8](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §8](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('dungeon.bsp'))"]
  rng --> alg[BSP dungeon]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `corridors`, `depth`, `floor`, `rooms`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 2.6 | 0.17 |
| csharp | 257×257 | 5.2 | 0.34 |
| wasm-node | 257×257 | 4.4 | 0.29 |

## Try it
```bash
pgk gen --generator dungeon.bsp --seed 7 --param w=64 --param h=40
```
