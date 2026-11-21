# `terrain.fbm` — Integer fBm terrain

Value noise in Q16 fixed point with a smoothstep fade, summed over octaves; heights become biomes through thresholds.

![terrain.fbm, seed 7](../img/terrain.fbm.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=terrain.fbm&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Heights in [0, 65535]; every cell has a biome.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 2–1025 |
| `h` | integer 2–1025 |
| `octaves` | integer 1–8 |
| `scale` | integer 1–1024 |
| `bands` | array (1–15 items) |

Knobs in one line: octaves 1–8, scale (cell size of octave 0), bands (thresholds). Defaults and error codes: [`spec/ALGORITHMS.md` §6](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §6](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('terrain.fbm'))"]
  rng --> alg[Integer fBm terrain]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `biome_0`, `biome_1`, `biome_2`, `biome_3`, `biome_4`, `biome_5`, `max_height`, `mean_height`, `min_height`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 137.2 | 9.06 |
| csharp | 257×257 | 109.8 | 7.25 |
| wasm-node | 257×257 | 133.3 | 8.80 |

## Try it
```bash
pgk gen --generator terrain.fbm --seed 7 --param w=96 --param h=64
```
