# Commercial sheet

**Name:** Seedworks (NuGet `Trysac.Seedworks`) · **Licence:** MIT

**Elevator pitch:** Procedural levels break the moment a seed must mean the same thing on a
server, in a browser and in the engine — most generators are tied to one runtime and drift.
Seedworks makes 13 generators produce byte-identical maps in C#, C++ and WebAssembly, proven
by 260 golden hashes and 0 disagreements in 100 000 random cross-checks.

**Proofs:** 260/260 golden cases in three runtimes · crossdiff 0 disagreements · property tests
for every generator invariant · C# line coverage ≥ 96 % · WASM module ≤ 300 KB gzip (target).

**Audience:** Unity/Unreal developers, engine/tools/C++ recruiters, buyers of the Trysac Kits.

**Differentiator:** unlike Dungeon Architect (paid, engine-bound) or single-algorithm libraries,
Seedworks treats determinism across languages as a verifiable contract.

**Hook (launch question):** "If two players type the same seed, do they really get the same
world — on PC, on the server and in the browser?"

## Launch post (draft for Resonar — needs Miguel's review)
> Same seed, same world. I specified 13 procedural generators draw by draw, implemented them in
> C# and in C++ from that one spec, compiled the C++ to WebAssembly, and made the three agree
> byte for byte: 260 golden hashes, 0 disagreements in 100 000 random cross-checks. Try a seed:
> https://seedworks.<domain>/?g=dungeon.graph&seed=404
