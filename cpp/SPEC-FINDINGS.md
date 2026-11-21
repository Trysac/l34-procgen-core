# Spec findings from the C++ implementation (spec 1.0.0)

The C++ core was written from `spec/ALGORITHMS.md` only; the C# CLI was used as a black box
(`cpp/tools/compare_with_csharp.py`). This file lists every place where the two disagreed, or where
the spec text did not decide the output on its own and the C++ choice happened to agree with C#.

Golden fixtures proposed by C# (`spec/fixtures/golden.jsonl`, 260 cases): **260/260 match** on the
first C++ build. Differential run: 272 `gen` cases (stdout bytes + exit code), `hashes` over 271
lines, 5000 random requests via `hashes`: 0 generator mismatches; the 2 remaining CLI-level
differences were F2 and F3 below.

**Final status (after the coordinator applied F1-F4 to C# and to the spec text):** re-run of
`compare_with_csharp.py --fuzz 5000` against the rebuilt C# CLI: 272 `gen` cases, `hashes` over
271 lines and 5000 random requests -> **0 mismatches**; 10 extra `--param` CLI edge cases -> 0
differences; golden 260/260 natively and 260/260 through the WASM module. `spec/ALGORITHMS.md`
and `spec/cli-help.txt` were re-synced from the main checkout; no C++ output changed except the
CLI rule "JSON with any non-integer number anywhere -> string" (C++ first only checked a
top-level number).

## Discrepancies with the C# implementation

### F1 - `building.floorplan` contradiction stats (spec silent; matched C#) - 3 min
- Request: `{"generator":"building.floorplan","seed":"0","params":{"w":5,"h":5,"floors":1,"rooms":[{"type":"guard","min_area":256}]}}`
- C#: `"stats":{"rooms_placed":0}`; C++ (first version): `"stats":{}`.
- Spec 11 step 3 only says "`f == floors` -> status `contradiction`"; 3.1 lists `stats {}` for
  contradiction results, and only dungeon.graph names a contradiction stat (`placed`).
- Both readings are allowed by the text. C++ now emits `rooms_placed` = number of rooms assigned
  before the failing one (verified against C# on 3 cases). **Spec fix:** say so in section 11.

### F2 - `wfc.tiled` `tileset` of the wrong JSON type (C# wrong, C++ kept) - 4 min
- Request: `{"generator":"wfc.tiled","seed":"7","params":{"tileset":3}}`
- C#: `[{"code":"invalid","param":"tileset"}]`; C++: `[{"code":"type","param":"tileset"}]`.
- Spec 2.2: "wrong JSON type -> `type`; ... value not in the enum -> `invalid`". Spec 10's
  "any violation -> `tileset`/`invalid`" is attached to the inline object description
  (names, weights, sockets). A number is neither a string nor an object, so the general rule gives
  `type`. C# is also inconsistent with itself: `path.td_route` `{"goal":1}` gives `goal`/`type` in
  both implementations. **I believe C# is wrong.** Spec fix: state explicitly "not a string and not
  an object -> `type`".

### F3 - `pgk gen` writes non-ASCII as `?` on stdout (C# CLI bug, not a spec issue) - 3 min
- Request: `{"generator":"maze.wilson","seed":"7","params":{"😀":1}}` (error param is
  the key, U+1F600).
- C# stdout: `"param":"??"`; C++ stdout: the 4 UTF-8 bytes `F0 9F 98 80`.
- C# `gen -o file` and `hashes` produce the correct UTF-8 (same hash as C++), so the bug is the
  C# console encoding on Windows. Spec 3.3 requires UTF-8 bytes. **C# is wrong.**

### F4 - `pgk gen --param w=1e1` (CLI contract; C# crashes) - 2 min
- C#: unhandled `System.FormatException` ("non-integer numbers have no canonical form"), exit code
  non-standard. C++: the value is valid JSON but has no canonical form, so it is taken as the string
  `"1e1"` -> `w`/`type`, exit 4.
- cli-help.txt: "Parameter values are parsed as JSON when valid ... and taken as strings otherwise"
  does not cover valid-but-non-canonical JSON. **Spec fix:** define it (C++ reading: string), and
  forbid crashing (exit codes are a closed list).

## Ambiguities resolved the same way by both implementations (record for the next spec revision)

None of these cost debugging time (the C++ choice matched on the first try), but each needed a
judgement call while writing the code:

1. 7 `path.td_route`: when the budget is exceeded, is the 100 001st expansion counted in the
   `expansions` stat? (both: yes, `expansions += 1` happens before the check). Contradiction
   stats are `attempts` and `expansions` - not stated in the spec.
2. 7 branches: the "n in R -> join" rule can never fire (cells adjacent to R are joined
   through the `q == 1` rule before being entered); joining does not count an expansion.
3. 10 `wfc.tiled` contradiction stats `backtracks`, `decisions` - not stated. `distinct_tiles`
   counts distinct indices in the final grid.
4. 4 Eller step 3: `if set[i] != set[i+1] and bounded(2) == 0` is short-circuit (no draw when the
   sets are equal). Worth saying explicitly, as for braid.
5. 4 maze `w`/`h`: `odd` is only checked when the value is in range (`w: 1026` -> only `range`).
6. 6 terrain legend: the named legend is used when `bands` *equals* the default, also when given
   explicitly (necessary, since the normalised params are identical).
7. 11 building: layers `floor1..`, hall nodes `100+f` and stairs edges exist for every floor in
   `floors`, not only `floors_used`; the stairs cell is labelled 255 on every floor; the door edge
   is emitted on the west/north cell of the pair (E or S edge); hall node rectangle is the hall
   column/row; exterior edge draws happen for all floors before any other placement.
8. 3.1 `invalid_params`: `seed` is echoed only when valid; `generator` is echoed whenever it is a
   string, even an unknown one.
9. 2.1: "first failure wins" is in text order: a syntax error before a too-deep container gives
   `json`; a duplicate key before it gives `duplicate_key` (tested both orders).
10. CLI: `--param =3` (empty key) is a usage error (exit 2) in C#; C++ matched it after one probe.

## Time log
| Item | Minutes |
|---|---|
| F1 building contradiction stats | 3 |
| F2 tileset type vs invalid | 4 |
| F3 C# stdout encoding | 3 |
| F4 `--param` non-canonical JSON / empty key | 4 |
