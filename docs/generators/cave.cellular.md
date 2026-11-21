# `cave.cellular` — Cellular-automaton cave

Random fill, birth/survive smoothing steps, then only the largest 4-connected region is kept.

![cave.cellular, seed 7](../img/cave.cellular.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=cave.cellular&seed=7`.*

## Invariants (checked by property tests in C# and C++)
One connected floor region; solid border.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 8–1025 |
| `h` | integer 8–1025 |
| `fill` | integer 0–100 |
| `steps` | integer 0–16 |
| `birth` | integer 0–8 |
| `survive` | integer 0–8 |
| `min_region` | integer 0–1050625 |

Knobs in one line: fill %, steps, birth, survive, min_region (retries up to 8 times). Defaults and error codes: [`spec/ALGORITHMS.md` §5](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §5](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('cave.cellular'))"]
  rng --> alg[Cellular-automaton cave]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `attempts`, `floor`, `largest_region`, `min_region_met`, `regions_removed`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 257×257 | 36.6 | 2.42 |
| csharp | 257×257 | 88.2 | 5.83 |
| wasm-node | 257×257 | 64.6 | 4.27 |

## Try it
```bash
pgk gen --generator cave.cellular --seed 7 --param w=64 --param h=40
```
