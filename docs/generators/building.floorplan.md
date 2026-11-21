# `building.floorplan` — Building floorplan

A hall spine from the entrance, rooms packed along it per floor, stairs aligned across floors; returns module placements.

![building.floorplan, seed 7](../img/building.floorplan.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=building.floorplan&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Every room reachable from the entrance; stairs aligned; windows only on exterior walls.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 5–32 |
| `h` | integer 5–32 |
| `floors` | integer 1–4 |
| `entrance_side` | `N` \| `E` \| `S` \| `W` |
| `rooms` | array (1–32 items) |

Knobs in one line: w, h (2 m modules), floors 1–4, entrance_side, rooms [{type, min_area}]. Defaults and error codes: [`spec/ALGORITHMS.md` §11](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §11](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('building.floorplan'))"]
  rng --> alg[Building floorplan]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `floors_used`, `interior_doors`, `placements`, `rooms`, `stairs`, `windows`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 32×32 | 8904.2 | 9.12 |
| csharp | 32×32 | 8054.2 | 8.25 |
| wasm-node | 32×32 | 8666.9 | 8.87 |

## Try it
```bash
pgk gen --generator building.floorplan --seed 7 --param w=12 --param h=8 --param floors=2
```
