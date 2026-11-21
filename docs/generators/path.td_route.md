# `path.td_route` — Tower-defense route

Budgeted depth-first search for a route with length and turn limits that never touches itself, plus up to two branches and build slots.

![path.td_route, seed 7](../img/path.td_route.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g=path.td_route&seed=7`.*

## Invariants (checked by property tests in C# and C++)
Route from every spawn to the goal; length and turns within range; no self-contact in the 4-neighbourhood.

## Parameters
| Name | Domain |
|---|---|
| `w` | integer 8–128 |
| `h` | integer 8–128 |
| `spawns` | integer 1–3 |
| `goal` | `N` \| `E` \| `S` \| `W` |
| `min_len` | integer 2–16384 |
| `max_len` | integer 2–16384 |
| `max_turns` | integer 0–1000 |
| `buildable_ratio` | integer 0–100 |

Knobs in one line: spawns 1–3, goal side, min_len, max_len, max_turns, buildable_ratio. Defaults and error codes: [`spec/ALGORITHMS.md` §7](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` §7](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('path.td_route'))"]
  rng --> alg[Tower-defense route]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: `attempts`, `branch_cells`, `buildable`, `expansions`, `length`, `turns`.

## Cost
| Implementation | Size | ns/cell (median) | ms (median) |
|---|---|---|---|
| cpp | 128×128 | 51.9 | 0.85 |
| csharp | 128×128 | 73.0 | 1.20 |
| wasm-node | 128×128 | 78.7 | 1.29 |

## Try it
```bash
pgk gen --generator path.td_route --seed 7 --param w=24 --param h=16 --param spawns=2
```
