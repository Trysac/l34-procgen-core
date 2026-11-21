# The determinism contract

**Same request → same bytes**, in C#, in native C++ and in C++ compiled to WebAssembly, on any
OS. This page explains the rules that make that true; the normative text is
[`spec/ALGORITHMS.md`](../spec/ALGORITHMS.md).

## 1. One random stream per request
```
s         = seed XOR FNV1a64(generator_id)
initstate = SplitMix64(s); initseq = SplitMix64(s)     # two draws from one SplitMix state
rng       = PCG32 XSH-RR, seeded like O'Neill's pcg32_srandom_r(initstate, initseq)
```
`System.Random`, `std::mt19937`, `UnityEngine.Random` and `FMath::Rand` are banned: their
algorithms differ between runtimes or versions. Including the generator id in the seed means
`maze.prim` and `maze.wilson` with seed 42 do not share draws.

## 2. Derived draws are specified too
| Draw | Method |
|---|---|
| `bounded(n)` | Lemire's multiply-shift with rejection (unbiased, 32×32→64) |
| `range(lo, hi)` | `lo + bounded(hi − lo + 1)` (inclusive) |
| `chance(p)` | `bounded(100) < p` |
| `shuffle` | Fisher–Yates, descending, `j = bounded(i + 1)` |
| `weighted` | cumulative integer weights, first index with `cum > bounded(total)` |

A modulo (`rand() % n`) or an ascending Fisher–Yates would still "look random" and silently
break cross-language identity.

## 3. No floating point in generation
Noise, fades, interpolation and geometry use integers or Q16.16 fixed point with defined rounding
(`fade(t) = t²(3·2¹⁶ − 2t) >> 32`, `lerp = (a(2¹⁶ − s) + b·s) >> 16`). Delaunay uses exact `i64`
orientation and in-circle predicates. Engines convert to `float` *after* generation.

## 4. Total order everywhere
Nothing iterates over a hash table. BFS visits N, E, S, W; "farthest" ties go to the lowest
index; edges are sorted `(a, b, kind)`; placements `(floor, y, x, module, rot)`. WFC propagation is
order-free because arc consistency has a unique fixpoint.

## 5. Errors are deterministic too
A bad request yields `invalid_params` with errors sorted by `(param, code)` — the same list in
every runtime. That is why the JSON reader is our own ([ADR-0003](adr/0003-own-strict-json-parser.md)):
duplicate keys, `31.0`, invalid UTF-8 and nesting depth are classified identically.

## 6. Canonical bytes and the hash
Results are emitted as RFC 8785 canonical JSON (sorted keys, no whitespace, integers only), so
`SHA-256(result)` is a fingerprint of the world. Seeds travel as decimal strings because
JavaScript numbers lose precision above 2⁵³.

## 7. How it is verified
| Check | Where | Scale |
|---|---|---|
| Golden cases | `spec/fixtures/golden.jsonl` | 260 = 13 generators × 4 sizes × 5 seeds, in C#, C++ and WASM |
| Crossdiff | `tools/crossdiff` | 10 000 random (5 % hostile) requests per `make ci`, 100 000 per `make eval`; first disagreement shrunk and saved |
| Properties | FsCheck (C#), Catch2 (C++) | invariants of every generator over random seeds |
| Uniformity | Wilson on 3×3 | χ² over 19 200 samples of the 192 spanning trees |

## 8. Versioning
`spec_version` is SemVer. Changing the output for an existing request is a **major** version and
the previous algorithm stays selectable (`algo_version`) for at least one major version, so seeds
shared by players, daily challenges and replays keep working.
