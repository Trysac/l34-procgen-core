# `wfc.tiled` — Simple-tiled WFC

Wave function collapse over socket rules with a trail-based backtracker; contradictions are reported, never hidden.

![wfc.tiled, seed 7](../img/wfc.tiled.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=wfc.tiled&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Every neighbour pair satisfies the socket rules, or status `contradiction`.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 2–128 |
| `h` | integer 2–128 |
| `max_backtracks` | integer 0–10000 |
| `tileset` | built-in name or inline `{tiles:[…]}` |

Knobs in one line: tileset (paths, pipes, dungeon or inline), max_backtracks. Defaults and error codes: [`spec/ALGORITHMS.md` §10](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §10](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('wfc.tiled'))"]
  rng --> alg[Simple-tiled WFC]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `backtracks`, `decisions`, `distinct_tiles`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 128×128 | 477.6 | 7.82 |
| csharp | 128×128 | 17677.2 | 289.62 |
| wasm-node | 128×128 | 576.6 | 9.45 |

## Try it
```bash
pgk gen --generator wfc.tiled --seed 7 --param w=24 --param h=16 --param tileset="pipes"
```
