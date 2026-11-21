# Recipe for agents: add a generator (example: `maze.sidewinder`)

Goal: a new generator that both implementations produce bit-identically. Follow the steps in
order; each step has a check.

1. **Spec first.** Add a section to `spec/ALGORITHMS.md` (§4 for mazes): parameters with
   defaults and ranges, every random draw in order (`bounded`, `range`, `chance`, `shuffle`),
   tie-breaks, markers and stats. Sidewinder: for each row, run cells; at each cell
   `close = (i == cw-1) or (j > 0 and bounded(2) == 0)`; when closing a run in rows `j > 0`,
   carve N from `run[bounded(len run)]`; row 0 is one corridor.
   *Check:* someone could implement it without reading code.
2. **Schema.** Add the id to the `generator` enum and an `allOf` rule in
   `spec/schemas/procgen-request.v1.json`. *Check:* `make schemas`.
3. **C#.** Add a case to `MazeAlgo` and a method in `csharp/src/Seedworks/Generators/Maze.cs`;
   register it in `Procgen.All`. *Check:* `make test` (add the id to `InvariantTests.Mazes`).
4. **C++.** Same in `cpp/src/` and the generator table; Catch2 property test. *Check:*
   `ctest --test-dir cpp/build`.
5. **Crossdiff.** `CROSSDIFF_COUNT=20000 make crossdiff`. *Check:* 0 disagreements. A
   disagreement is first a spec question: fix the text, then the code.
6. **Golden.** Add 20 cases (4 sizes × 5 seeds) with `tools/gen-fixtures` (minor spec version:
   existing hashes must not change). *Check:* `make golden` on the three runtimes.
7. **Everything that lists generator ids** (AR-13): the schema enum, `Procgen.All` (C#),
   `kGeneratorIds` and the dispatch table (C++), the colours in `web/src/render.ts`, a preset in
   `spec/presets/presets.json`, `tools/gen-docs/gen_docs.py` (`INFO`), and the bench size limits in
   both `pgk bench` implementations and `tools/wasm-bench.mjs`. Regenerate the TS types
   (`cd web && npm run types`). Update the "260" wording in README, badges and `portfolio.yaml` to
   the new total.
8. **Docs.** `python -I tools/gen-docs/gen_docs.py --pgk <pgk>`; CHANGELOG entry; ADR if a
   choice was made. *Check:* `make ci` green, then merge.
