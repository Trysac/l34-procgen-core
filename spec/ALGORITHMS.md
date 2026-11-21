# Seedworks normative algorithm specification — spec_version 1.0.0

This document is **normative**. Every implementation (C#, C++, C++→WASM) must follow it
step by step: the same random draws, in the same order, with the same integer arithmetic.
Two implementations that follow it produce byte-identical canonical results, verified by the
SHA-256 hashes in `spec/fixtures/`. When the text and an implementation disagree, the text
wins; when the text is ambiguous, that is a **spec bug**: fix the text, bump the version if
outputs change, and record the case in `devlog/errors.jsonl` with `category: spec`.

Notation: `u32`/`u64` are unsigned integers with wrap-around arithmetic, `i64` is a signed
64-bit integer, `/` on non-negative integers is floor division, `>>` on `i64` is arithmetic.
No floating point is used anywhere in generation, validation or serialisation.

## 1. Random number generation

### 1.1 FNV-1a 64
```
fnv1a64(bytes): h = 0xcbf29ce484222325; for b in bytes: h = (h XOR b) * 0x100000001b3 (u64); return h
```
The generator id is hashed as its ASCII bytes (`"maze.wilson"`).

### 1.2 SplitMix64
```
splitmix64_next(state):          # state is u64, updated in place
  state = state + 0x9E3779B97F4A7C15
  z = state
  z = (z XOR (z >> 30)) * 0xBF58476D1CE4E5B9
  z = (z XOR (z >> 27)) * 0x94D049BB133111EB
  return z XOR (z >> 31)
```

### 1.3 PCG32 (XSH-RR 64/32)
```
pcg_step(p): p.state = p.state * 6364136223846793005 + p.inc         (u64)
next_u32(p):
  old = p.state; pcg_step(p)
  xorshifted = u32(((old >> 18) XOR old) >> 27)
  rot = u32(old >> 59)
  return (xorshifted >> rot) OR (xorshifted << ((32 - rot) AND 31))    (u32)
pcg_seed(initstate, initseq):            # O'Neill's pcg32_srandom_r
  p.state = 0; p.inc = (initseq << 1) OR 1
  pcg_step(p); p.state = p.state + initstate; pcg_step(p)
```

### 1.4 Stream of a generator
```
s = seed XOR fnv1a64(generator_id)
initstate = splitmix64_next(s); initseq = splitmix64_next(s)   # same SplitMix state, two draws
rng = pcg_seed(initstate, initseq)
```
Each request creates exactly one stream; every draw in this document comes from it.

### 1.5 Derived draws
```
bounded(n), 1 <= n <= 2^32-1   # Lemire, with rejection; n = 0 never happens (every call site guarantees n >= 1)
  x = next_u32(); m = u64(x) * u64(n); l = u32(m)
  if l < n:
    t = u32(0 - n) mod n        # (2^32 - n) mod n, computed in u32
    while l < t: x = next_u32(); m = u64(x) * u64(n); l = u32(m)
  return u32(m >> 32)
range(lo, hi)  = lo + bounded(hi - lo + 1)        # inclusive, requires lo <= hi
chance(pct)    = bounded(100) < pct
shuffle(a)     : for i = len(a)-1 down to 1: j = bounded(i+1); swap(a[i], a[j])
weighted(ws)   : total = sum(ws) (all ws >= 1); r = bounded(total);
                 return the smallest i with cum[i] > r, where cum[i] = ws[0] + ... + ws[i]
```
`bounded(1)` still consumes one `next_u32()`. A `shuffle` of length ≤ 1 consumes nothing.

### 1.6 Common geometry
- Grid cell `(x, y)`, index `y*w + x` (row-major), `0 <= x < w`, `0 <= y < h`.
- Directions, always iterated in this order: `N=0 (0,-1)`, `E=1 (1,0)`, `S=2 (0,1)`, `W=3 (-1,0)`;
  `opposite(d) = (d+2) mod 4`. Moore (8) neighbourhood only where stated.
- BFS uses a FIFO queue and visits neighbours in direction order; "farthest" ties go to the
  lowest index.

## 2. Request handling (identical in every implementation)

### 2.1 Limits and JSON
1. A request larger than **65 536 bytes** → error `{"param":"$","code":"too_large"}`.
2. The text is parsed with a strict RFC 8259 recursive-descent parser (the reference is
   `csharp/src/Seedworks/Json/JsonReader.cs` and `cpp/src/json.cpp`): UTF-8 only, no BOM, no
   comments, no trailing commas, escapes `\" \\ \/ \b \f \n \r \t \uXXXX` (surrogate pairs
   must be complete), raw control characters < 0x20 rejected. The first failure wins:
   - entering an array or object at nesting depth > **16** (the top-level object is depth 1)
     → `{"param":"$","code":"depth"}`;
   - a repeated key in one object → `{"param":"$","code":"duplicate_key"}`;
   - any other syntax error, invalid UTF-8 or trailing content → `{"param":"$","code":"json"}`.
3. A number is an **integer** when its token has no fraction and no exponent and its value
   fits in `i64`; every other number is a **non-integer** and fails any integer parameter
   with code `type`.
4. The top-level value must be an object, otherwise `{"param":"$","code":"type"}`.

### 2.2 Request fields
| Key | Rule | Error |
|---|---|---|
| `schema` | required, exactly `"procgen-request.v1"` | `schema` / `invalid` |
| `generator` | required string, one of the 13 ids | `generator` / `unknown` |
| `seed` | required string `0` or `[1-9][0-9]*`, value ≤ 2^64−1 | `seed` / `invalid` |
| `params` | optional object (missing = `{}`) | `params` / `type` |
| `algo_version` | optional string; spec 1.x accepts only `"1"`; never echoed in the result | `algo_version` / `invalid` |
| other keys | not allowed | `<key>` / `unknown` |

Parameters are only validated when `generator` is valid and `params` is an object. Every
parameter is optional and has a default. For each declared parameter that is present:
wrong JSON type → `type`; integer outside its range → `range`; value not in the enum →
`invalid`; plus the extra codes listed per generator. Unknown parameter keys → `unknown`.
Cross-parameter checks run only when both parameters are individually valid. A value that
fails one check is not checked further (e.g. maze `w: 1026` gives only `range`, never `odd`).
"First failure wins" in §2.1 means first in text order (a syntax error before a too-deep
container gives `json`; a duplicate key before it gives `duplicate_key`).

All errors of a request are collected, **deduplicated and sorted by (`param`, `code`)**
comparing the **UTF-8 bytes** of the strings (this differs from the UTF-16 order that JCS uses
for object keys in §3.3 when a key is above U+FFFF and another in U+E000–U+FFFF). If there is at least one error the result is `invalid_params`.

## 3. Result format (`procgen-result.v1`)

### 3.1 Shapes
`ok` and `contradiction` results contain exactly these keys:
```
schema "procgen-result.v1", spec_version "1.0.0", generator, seed (canonical decimal string),
status "ok" | "contradiction", params (the normalised parameters, defaults applied),
grid (object, or null when status is contradiction), graph {nodes:[], edges:[]},
placements [], markers [], stats {}
```
`invalid_params` results contain exactly: `schema, spec_version, generator` (the given string,
or null if it was missing or not a string), `seed` (canonical string, or null when invalid),
`status "invalid_params"`, `errors [{param, code}]`.

- `grid`: `{ "w", "h", "legend": {"<value>": "<name>"}, "layers": { "<name>": layer } }`;
  the legend describes the layer `tiles`. A layer is `{"encoding", "data"}`.
- `graph.nodes[]`: `{ "id", "x", "y", "w", "h", "floor", "tags": [sorted strings] }`,
  sorted by `id`. `graph.edges[]`: `{ "a", "b", "kind" }` with `a < b` (and `"locked"` boolean
  in `dungeon.graph`), sorted by (`a`, `b`, `kind`).
- `placements[]`: `{ "module", "x", "y", "floor", "rot" }`, sorted by
  (`floor`, `y`, `x`, module order, `rot`), module order:
  `floor, wall, wall_window, door, corner, stairs, roof_flat, roof_edge`.
- `markers[]`: `{ "kind", "x", "y" }` in the order each generator emits them.
- `stats`: object of integers.

### 3.2 Layer encodings
- `u8-rle-base64`: the cells in index order are cut into maximal runs of equal value, each run
  split into chunks of at most 255; each chunk is the two bytes `count, value`. The byte string
  is encoded with standard Base64 (RFC 4648 §4, with `=` padding).
- `u16le-rle-base64`: same, each chunk is three bytes `count, value & 0xFF, value >> 8`.

### 3.3 Canonical form and hash
Results are serialised in the canonical JSON of RFC 8785 (JCS): no whitespace, object keys
sorted by UTF-16 code units (all keys are ASCII, so byte order), integers in shortest decimal
form, strings with only `"` `\\` and control characters escaped (`\b \t \n \f \r`, others as
`\u00xx` lower-case). Implementations emit this form directly. **The hash of a result is the
lower-case hex SHA-256 of its canonical UTF-8 bytes.** `pgk hash` re-canonicalises any input
(and rejects non-integer numbers).

## 4. Mazes (`maze.*`)

Parameters: `w` 31, `h` 31 (integers 5–1025, odd → else code `odd`), `braid` 0 (0–100).
`maze.growing_tree` adds `mix` (object with optional integer keys `newest`, `random`,
`oldest`, each 0–100, missing = 0; default `{"newest":75,"random":25,"oldest":0}`; unknown key
or non-integer → `mix`/`type`; out of range → `mix`/`range`; sum ≠ 100 → `mix`/`sum`).

Cells: `cw = (w-1)/2`, `ch = (h-1)/2`, `N = cw*ch`; cell `k = j*cw + i` is tile `(2i+1, 2j+1)`.
All tiles start as wall (0). Cell tiles are floor (1) once the cell is in the maze; carving the
passage from cell `c` in direction `d` sets to floor the tile between them (and both cells).
A neighbour of a cell exists when it is inside `cw × ch`.

- **backtracker**: `start = bounded(N)`; visited; stack `[start]`. While the stack is not
  empty: `c` = top; `U` = unvisited neighbour directions in direction order; if `U` empty pop,
  else `d = U[bounded(len U)]`, carve, mark the neighbour visited and push it.
- **prim**: `start = bounded(N)`, mark in. Frontier list `F` (no duplicates): append the
  neighbours of `start` that are not in, in direction order. While `F` not empty:
  `i = bounded(len F)`, `f = F[i]`, `F[i] = F[last]`, remove last. `D` = directions from `f`
  to cells that are in, in direction order; `d = D[bounded(len D)]`; carve from `f` in `d`;
  mark `f` in; append the neighbours of `f` that are neither in nor in `F`, in direction order.
- **kruskal**: edge list: for `k` in `0..N-1`: if `i+1 < cw` add `(k, E)`; if `j+1 < ch` add
  `(k, S)`. `shuffle` it. Process in order with union-find; carve when the two cells are in
  different sets.
- **wilson**: `in_tree[bounded(N)] = true`. For `k` in `0..N-1`, if not in tree: random walk
  `cur = k`; while `cur` not in tree: `V` = existing neighbour directions in direction order,
  `d = V[bounded(len V)]`, `walk[cur] = d`, `cur` = neighbour. Then `cur = k`; while `cur` not
  in tree: mark it, carve from `cur` in `walk[cur]`, `cur` = that neighbour. (Loop erasure is
  implicit in overwriting `walk`.)
- **eller**: row array `set[cw]` (0 = none), counter `next = 1`. For row `j` in `0..ch-1`:
  1. for `i` in order: if `set[i] == 0`: `set[i] = next`, `next = next + 1`.
  2. Relabel the row by first occurrence to `1, 2, ...` and set `next` = (labels used) + 1.
     (Relabelling never changes the output, it only bounds memory to O(w).)
  3. If `j < ch-1`: for `i` in `0..cw-2`: if `set[i] != set[i+1]` and `bounded(2) == 0`
     (short-circuit: no draw when the two sets are equal):
     carve E from `(i, j)` and, with `old = set[i+1]` captured before the loop, replace every
     `set[x] == old` by `set[i]`.
     Then `down[i] = (bounded(2) == 0)` for each `i` in order. Then, scanning `i` ascending,
     for each set label at its first occurrence: if none of its cells has `down`, let `M` be
     its cells ascending and set `down[M[bounded(len M)]] = true`. Carve S from every `down`
     cell; next row `set[i] = down[i] ? set[i] : 0`.
  4. If `j == ch-1`: for `i` in `0..cw-2`: if `set[i] != set[i+1]`: carve E and merge as above
     (no draw).
- **growing_tree**: `start = bounded(N)`; visited; ordered list `L = [start]` (insertion
  order, removals keep the order of the others). While `L` not empty: `r = bounded(100)`;
  `idx = len-1` if `r < newest`, else `bounded(len)` if `r < newest + random`, else `0`.
  `c = L[idx]`; `U` unvisited neighbour directions; if empty remove `L[idx]`, else
  `d = U[bounded(len U)]`, carve, mark visited, append the neighbour to `L`.
  (A Fenwick tree over insertion slots gives O(log N) order statistics.)

**Braid** (all mazes, after generation): `open(c)` = number of passages of cell `c`.
`D` = cells with `open == 1` in index order, computed once. For each `c` in `D`: if
`open(c) != 1` skip; if `bounded(100) >= braid` skip; `C` = directions to existing neighbours
not yet connected to `c`, in direction order; if empty skip; carve `C[bounded(len C)]`;
`braided = braided + 1`. With `braid = 0` the draws still happen (each `bounded(100) >= 0`).

**Markers and stats**: BFS over the cell graph from cell 0 → farthest `a`; BFS from `a` →
farthest `b`. Markers: `start` at tile of `a`, `goal` at tile of `b`. Stats:
`cells = N`, `passages` (carved passages), `dead_ends` (open = 1), `junctions` (open ≥ 3),
`straights` (open = 2, opposite directions), `turns` (open = 2, not opposite),
`longest_path` (BFS distance a→b in passages), `braided`, `river_pct = straights*100/N`.
Grid legend `{"0":"wall","1":"floor"}`, layer `tiles` `u8-rle-base64`. Graph empty.

## 5. `cave.cellular`
Parameters: `w` 64, `h` 48 (8–1025), `fill` 45 (0–100), `steps` 4 (0–16), `birth` 5 (0–8),
`survive` 4 (0–8), `min_region` 1 (0–1 050 625). Values: 0 wall, 1 floor.

Attempt loop, `attempt = 1..8`:
1. For each cell in index order: border cells are wall (no draw); interior cells are wall if
   `bounded(100) < fill`, else floor.
2. `steps` times, double-buffered: for each interior cell, `n` = walls among its 8 neighbours;
   a wall stays wall iff `n >= survive`; a floor becomes wall iff `n >= birth`. Border stays wall.
3. Label 4-connected floor regions scanning cells in index order (BFS). Keep the largest region
   (ties → the one found first); turn all others into wall. `regions_removed = regions - 1`
   (0 if no floor).
4. If `largest >= min_region` or `attempt == 8`: stop; otherwise next attempt continues the
   same stream.

Markers: `start` at the lowest-index floor cell (none if no floor). Stats: `floor`,
`regions_removed`, `largest_region`, `attempts`, `min_region_met` (1/0).
Legend `{"0":"wall","1":"floor"}`.

## 6. `terrain.fbm`
Parameters: `w` 128, `h` 128 (2–1025), `octaves` 5 (1–8), `scale` 32 (1–1024),
`bands` default `[16384,24576,32768,45056,53248]` (array of 1–15 integers in 0–65535; not an
array of integers → `type`; length or value out of range → `range`; not strictly ascending →
`order`).

```
seeds[o] = next_u32()  for o in 0..octaves-1
lattice(ix, iy, s): k = (u32(ix)*0x8DA6B343) XOR (u32(iy)*0xD8163841) XOR (s*0xCB1AB31F)   # cast first, u32 wrap
                    k ^= k>>16; k *= 0x7FEB352D; k ^= k>>15; k *= 0x846CA68B; k ^= k>>16
                    return k >> 16                       # 0..65535
fade(t)    = (u64(t)*t*(196608 - 2*t)) >> 32           # t in 0..65535, Q16
lerp(a,b,s)= (a*(65536 - s) + b*s) >> 16                 # u64
noise_o(x,y): cs = max(1, scale >> o); ix = x/cs; iy = y/cs
              sx = fade(((x - ix*cs) << 16) / cs); sy = fade(((y - iy*cs) << 16) / cs)
              top = lerp(L(ix,iy), L(ix+1,iy), sx); bot = lerp(L(ix,iy+1), L(ix+1,iy+1), sx)
              return lerp(top, bot, sy)                  # L = lattice(.,., seeds[o])
height(x,y) = ( sum_o noise_o(x,y) * 2^(octaves-1-o) ) / (2^octaves - 1)
biome(x,y)  = number of bands b with height >= b
```
Layers: `tiles` = biome (`u8-rle-base64`), `height` (`u16le-rle-base64`). Legend: with the
default 5 bands `deep_water, water, beach, grass, forest, mountain` (also when `bands` is given
explicitly and equals the default); otherwise `biome_0..n`.
Stats: `min_height`, `max_height`, `mean_height` (floor), `biome_<k>` count for every biome.
No markers.

## 7. `path.td_route`
Parameters: `w` 24, `h` 16 (8–128), `spawns` 1 (1–3), `goal` `"E"` (`N|E|S|W`),
`min_len` 20 (2–16384), `max_len` 200 (2–16384), `max_turns` 12 (0–1000),
`buildable_ratio` 40 (0–100); cross check `min_len > max_len` → `min_len`/`order`.
Values: 0 empty, 1 path, 2 buildable.

Edge cell of side `s` at position `p`: `N (p,0)`, `E (w-1,p)`, `S (p,h-1)`, `W (0,p)`;
`len(s)` = `w` for N/S, `h` for E/W. Border cell = any cell with x or y on the edge.
`expansions` counts every pushed cell; the budget is **100 000 per attempt**.

**Main route**: `s0 = opposite(goal)`. For `attempt` 1..4: `start = edge(s0, range(1, len(s0)-2))`,
`target = edge(goal, range(1, len(goal)-2))`; depth-first search; stop at the first success.
The search is iterative with the semantics of this recursion (path initially `[start]`,
`prev = -1`, `len = 1`, `turns = 0`):
```
ext(c, prev, len, turns):
  if c == target: return true
  dirs = [0,1,2,3]; shuffle(dirs)             # once, when c is entered
  for d in dirs:
    n = c + d
    skip if n outside the grid, or n on the path
    skip if n is a border cell and n != target
    nt = turns + (prev != -1 and d != prev ? 1 : 0);  skip if nt > max_turns
    nl = len + 1;  skip if nl > max_len
    skip if n != target and nl + manhattan(n, target) > max_len
    skip if n == target and nl < min_len
    skip if any 4-neighbour m of n, m != c, is on the path
    expansions += 1; if expansions > budget: abort the attempt (failure)
    push n; if ext(n, d, nl, nt): return true; pop n
  return false
```
**Branches** `k = 1 .. spawns-1`: side `sk = (s0+1) mod 4` for k = 1, `(s0+3) mod 4` for
k = 2. `R` = all route cells so far. For `attempt` 1..4: `start = edge(sk, range(2, len(sk)-3))`;
the attempt fails at once if `start` is in `R` or has a 4-neighbour in `R`. The search starts with
the same initial state (`[start]`, `prev = -1`, `len = 1`, `turns = 0`, shuffle on entry); there is
no `min_len` check and no Manhattan pruning; `branch_cells` counts the branch's own cells
including its start and excluding the joined cell of `R`. Search as above
with `target` removed and these rules for a candidate `n` (in this order): outside or on own
path → skip; `n` in `R` → **join** (success); border → skip; turns and `nl <= max_len`
checks; any 4-neighbour `m != c` of `n` on the own path → skip; `q` = 4-neighbours of `n` in
`R`: more than one → skip; then count the expansion and push `n`; if exactly one, join at it
(success) without entering `n`'s own `ext`.
If the main route or any branch fails all 4 attempts → status `contradiction` with stats
`expansions` and `attempts` only. The expansion that exceeds the budget is counted (the
increment happens before the check). Joining by stepping onto `R` counts no expansion; in
practice the `q == 1` rule always joins first, since a cell next to `R` is never entered.

**Buildable**: `free = w*h - |R|`; `target = free * buildable_ratio / 100`; candidates = cells
not in `R` with Chebyshev distance ≤ 2 to some cell of `R`, index order; `shuffle`; the first
`min(target, count)` become 2.

Markers: `spawn` for each spawn start (k order), then `goal`. Stats: `length` and `turns` of the
main route, `branch_cells` (cells added by branches), `buildable`, `expansions` (all
attempts), `attempts` (all). Legend `{"0":"empty","1":"path","2":"buildable"}`.

## 8. `dungeon.bsp`
Parameters: `w` 64, `h` 48 (16–513), `min_room` 4 (3–32), `max_depth` 4 (1–10),
`corridor` `"L"` (`L|straight`); cross check `w-2 < min_room + 2` or
`h-2 < min_room + 2` → `min_room`/`too_large`. `minp = min_room + 2`.

Recursive `node(rect, depth)` starting at `(1, 1, w-2, h-2)`, depth 0:
- If `depth == max_depth`, or neither split is possible → **leaf**: `rw = range(min_room, rect.w-2)`,
  `rh = range(min_room, rect.h-2)`, `x = rect.x + range(1, rect.w-rw-1)`,
  `y = rect.y + range(1, rect.h-rh-1)`; room index = number of rooms so far.
- Otherwise `canV = rect.w >= 2*minp`, `canH = rect.h >= 2*minp`. Both: V if
  `rect.w*4 > rect.h*5`, H if `rect.h*4 > rect.w*5`, else V if `bounded(2) == 0` else H.
  Only one: that one. V: `s = range(minp, rect.w-minp)`, children `(x,y,s,h)` then
  `(x+s,y,w-s,h)`; H likewise on `y`/`h`. Recurse into the first child, then the second, then
  **connect**: among (room in first subtree, room in second subtree) take the pair with the
  smallest Manhattan distance between centres, ties by lowest (first index, second index).
  Centre = `(x + w/2, y + h/2)`. Corridor:
  - `L`: horizontal-first if `bounded(2) == 0` else vertical-first.
  - `straight` (ranges are inclusive: `lo = max(a.x, b.x)`, `hi = min(a.x+a.w-1, b.x+b.w-1)`):
    if the x-ranges of the two rooms overlap, a vertical segment at
    `X = (lo+hi)/2` from centre-y of the first to centre-y of the second; else if the y-ranges
    overlap a horizontal one at `Y = (lo+hi)/2`; else horizontal-first L (no draw).
  Horizontal-first from `(ax,ay)` to `(bx,by)`: cells `(x, ay)` for x between ax and bx, then
  `(bx, y)` for y between ay and by (inclusive). Vertical-first symmetric.
Rooms and corridors are floor (1), all else wall (0).

Graph: nodes = rooms (`floor` 0, `tags` []), edges `(a, b, "corridor")`. Markers: `start` at
centre of room 0. Stats: `rooms`, `corridors`, `floor` (floor tiles), `depth` (max leaf depth).

## 9. `dungeon.graph`
Parameters: `rooms` 12 (4–64), `w` 64, `h` 64 (32–512), `min_size` 4, `max_size` 8 (2–32),
`loop_ratio` 15 (0–100); `min_size > max_size` → `min_size`/`order`.

1. **Placement**: for room `i` in order, up to 200 tries: `rw = range(min_size,max_size)`,
   `rh = range(min_size,max_size)`; if `w-rw-1 < 1` or `h-rh-1 < 1` the try fails without more
   draws; else `x = range(1, w-rw-1)`, `y = range(1, h-rh-1)`; accept if for every placed room
   `B`: not (`x-2 < B.x+B.w` and `B.x < x+rw+2` and `y-2 < B.y+B.h` and `B.y < y+rh+2`).
   A room with no accepted try → status `contradiction` (stats `placed`).
2. **Delaunay** of centres (exact, brute force): for every `i<j<k` with
   `o = cross(pj-pi, pk-pi) != 0` (swap j,k if `o < 0`), the triangle is kept when no other
   point `m` has `incircle(pi,pj,pk,pm) > 0`:
   `incircle = (adx²+ady²)(bdx·cdy−cdx·bdy) − (bdx²+bdy²)(adx·cdy−cdx·ady) + (cdx²+cdy²)(adx·bdy−bdx·ady)`
   with `adx = ax−mx` etc. (`i64`). Edges = union of kept triangle edges. If no triangle is
   kept (collinear), edges join consecutive rooms sorted by (cx, cy, index).
3. **MST + loops**: weight = squared distance; sort by (weight, a, b); Kruskal → kind `mst`.
   For every remaining edge in that order: `chance(loop_ratio)` → kind `loop`.
4. **Tags** (on the final edge set: MST + loops): `start = bounded(rooms)`; BFS hops from start;
   `boss` = farthest. Every edge
   touching `boss` is `locked: true`, others false. `S` = rooms reachable from start without
   entering `boss`; key candidates = `S` minus start, ascending; `key = cand[bounded(len)]`,
   or `start` if empty (no draw). Treasure: `T` = rooms not in {start, boss, key} ascending;
   `P` = those of degree 1, or `T` if none; if `P` non-empty `treasure = P[bounded(len P)]`.
5. **Grid**: rooms floor; for each edge in sorted order a horizontal-first L between centres.

Nodes `{id=i, x, y, w, h, floor 0, tags}`; markers `start`, `boss`, `key`, `treasure`
(if any) at centres. Stats: `rooms`, `edges`, `mst_edges`, `loops`, `boss_distance`,
`dead_ends` (degree 1), `locked_edges`. Legend `{"0":"wall","1":"floor"}`.

## 10. `wfc.tiled`
Parameters: `w` 24, `h` 24 (2–128), `tileset` `"paths"` (`paths|pipes|dungeon`, or an inline
object `{"tiles":[{"name","weight","sockets":[n,e,s,w]}]}` with 1–64 tiles, names 1–32 chars
`[a-z0-9_]`, unique, weight 1–1000, sockets 0–255; a value that is neither a string nor an
object → `tileset`/`type`; an unknown name or any violation inside the object →
`tileset`/`invalid`),
`max_backtracks` 200 (0–10 000). Built-in tilesets are listed in `spec/tilesets/*.json` and
compiled into every implementation; their files are the source of truth.

Tile `u` may sit in direction `d` of tile `t` iff `t.sockets[d] == u.sockets[opposite(d)]`.
Domains are bit masks (tile `i` = bit `i`).
1. `prio[c] = next_u32()` for every cell in index order. All domains full.
2. Propagate to the fixpoint (arc consistency over the 4-neighbourhood). The fixpoint is
   unique, so the propagation order is free. An empty domain is a contradiction.
3. Loop: pick the cell with `popcount > 1` minimising (`popcount`, `prio`, index); none → done.
   Choose the tile with `weighted` over its tiles in ascending index; record a decision
   `(cell, tile, trail position)`; set the domain to that tile; propagate.
   While the state is a contradiction: if there is no decision or `backtracks ==
   max_backtracks` → status `contradiction`; else `backtracks += 1`, pop the last decision,
   restore every domain changed since its trail position, remove its tile from the cell's
   domain **recording that removal on the trail** (so popping an earlier decision undoes it), then
   propagate.
Layer `tiles` = tile index per cell; legend = index → name. Stats: `backtracks`, `decisions`
(collapses made, including those later undone), `distinct_tiles` (distinct tile indices in the
final grid). A contradiction result has stats `backtracks` and `decisions` only. No markers.

## 11. `building.floorplan`
Parameters: `w` 8, `h` 6 (modules of 2 m, 5–32), `floors` 2 (1–4), `entrance_side` `"S"`
(`N|E|S|W`), `rooms` default `[{living,8},{kitchen,4},{bath,2},{bedroom,6},{bedroom,4}]`
(array of 1–32 objects with exactly `type` (one of `living kitchen dining bedroom bath
storage workshop office common guard lookout`) and `min_area` (1–256); else `rooms`/`invalid`).

1. **Hall**: entrance N/S → vertical hall column `hx = range(2, w-3)`; E/W → horizontal row
   `hy = range(2, h-3)`. `L` = hall length (`h` or `w`). Region A is before the hall
   (depth `hx` or `hy`), region B after it (depth `w-hx-1` or `h-hy-1`).
2. **Stairs** (if `floors > 1`): position `t = range(1, L-2)` along the hall; same cell on
   every floor.
3. **Assignment**: floor `f = 0`, remaining lengths `remA = remB = L`. For each room in order:
   `need(R) = ceil(min_area / depth(R))`; try the region with more remaining length (tie A),
   then the other; if neither fits, `f += 1` with fresh lengths and retry; `f == floors` →
   status `contradiction` with the single stat `rooms_placed` (rooms assigned before the one
   that did not fit).
4. **Slack**: for each floor ascending, region A then B, with `k` rooms and slack
   `L - sum(need)`: repeat slack times `room[bounded(k)].len += 1` (skipped if `k = 0`; the
   region then stays circulation). Rooms are laid along the hall from coordinate 0 in
   assignment order.
5. **Labels** per floor: 0 circulation (hall and empty regions), 255 stairs, `r+1` room `r`.
6. **Doors**: for each room in index order, `i = bounded(len)`; the door is on the edge between
   its cell at position `start+i` next to the hall and the hall cell.
7. **Exterior edges**: per floor ascending, cells in index order, sides in direction order,
   for each side on the footprint boundary: entrance cell on floor 0 at `entrance_side` →
   `door`; room cell → `wall_window` if `bounded(100) < 40` else `wall`; otherwise `wall`.
   Entrance cell: the hall end on `entrance_side`.
Placements: `floor` on every cell of every floor (`rot` 0); `stairs` at the stairs cell on
floors `0..floors-2` (`rot` 0 for a vertical hall, 1 horizontal); exterior edges at their cell
with `rot` = side; interior edges, emitted as the cell's E (`rot` 1) or S (`rot` 2) edge when
the two labels differ and are not both circulation/stairs: `door` if it is a room door, else
`wall`; `corner` at `(0,0,0)`, `(w-1,0,1)`, `(w-1,h-1,2)`, `(0,h-1,3)` per floor; on
`floor = floors`, `roof_edge` on boundary cells and `roof_flat` inside, both with `rot` 0.
Layers, hall nodes and stairs edges exist for every floor in `0..floors-1`, used or not; the
stairs cell is labelled 255 on every floor.
Layers: `tiles` = labels of floor 0, `floor1..floor3` for upper floors (`u8-rle-base64`);
legend `{"0":"circulation","255":"stairs"}`. Graph: room nodes `id = r+1` (`x,y,w,h` of its
rectangle, `floor`, `tags [type]`), hall nodes `id = 100+f` (`tags ["hall"]`); edges
`(room, hall, "door")` and `(100+f, 101+f, "stairs")`. Markers: `entrance`. Stats: `rooms`,
`floors_used`, `windows`, `interior_doors`, `placements`, `stairs`.

## 12. Versioning
Normalised `params` (§3.1): every declared parameter appears once with its effective value;
`mix` is echoed with all three keys (missing ones as 0); a built-in `tileset` is echoed as its name
and an inline one as `{"tiles":[{name, weight, sockets}]}`; `bands` and `rooms` as arrays of
the effective values. In `dungeon.graph` "Delaunay" means the union of all empty-circumcircle
triangles: with four cocircular rooms both diagonals are kept (deterministic, maybe not planar).

`spec_version` is SemVer. Any change that alters a canonical result for an existing request is
a major version; the previous algorithm stays selectable through the request field `algo_version` for at least one
major version. Adding generators or optional parameters with output-preserving defaults is
minor.
