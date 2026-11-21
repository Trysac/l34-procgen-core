# Architecture

## C4 level 1 — context
```mermaid
flowchart LR
  dev[Game developer / tools programmer] -->|request JSON| sw[Seedworks]
  player[Player in a browser] -->|URL with the request| play[Playground]
  play --> sw
  sw -->|result JSON + SHA-256| unity[Unity game · Trysac Kit R27-P01]
  sw -->|result JSON + SHA-256| ue[Unreal game · Trysac Kit R27-P09]
  sw -->|same hash| server[Game server validating maps]
```

## C4 level 2 — containers
```mermaid
flowchart TB
  subgraph spec[spec/ — source of truth]
    alg[ALGORITHMS.md] --- sch[schemas/*.json] --- fx[fixtures: 260 golden] --- ts[tilesets, presets]
  end
  subgraph cs[csharp/]
    lib[Trysac.Seedworks netstandard2.1 + net10.0] --> pgkcs[pgk .NET]
  end
  subgraph cpp[cpp/]
    core[seedworks C++20 static lib] --> pgkcpp[pgk native]
    core --> capi[C ABI] --> wasm[seedworks.wasm wasm32-wasi]
  end
  subgraph web[web/]
    wrap[engine.ts] --> ui[playground · compare page]
  end
  spec --> cs & cpp
  wasm --> wrap
  pgkcs & pgkcpp --> xd[tools/crossdiff · golden check]
  ui --> pages[Cloudflare Pages seedworks.&lt;domain&gt;]
```

## C4 level 3 — components of one implementation (same in both languages)
| Component | C# | C++ | Responsibility |
|---|---|---|---|
| RNG | `Core/Rng.cs` | `src/rng.*` | FNV-1a64, SplitMix64, PCG32, bounded/range/shuffle/weighted |
| JSON | `Json/JsonReader.cs`, `Json/Canonical.cs` | `src/json.*` | strict parsing (§2.1), RFC 8785 output, SHA-256 |
| Validation | `Core/Common.cs` (`Params`) | `src/params.*` | defaults, ranges, error codes, unknown keys |
| Result | `Core/Common.cs` (`Result`, `Rle`) | `src/result.*` | grid layers, graph, placements, markers, stats, sorting |
| Generators | `Generators/*.cs` | `src/gen_*.cpp` | the 13 algorithms of the spec |
| Entry point | `Procgen.cs` | `src/seedworks.cpp`, `src/capi.cpp` | request → result, never throws |

Hexagonal reading: the generators are the domain (pure functions of request + stream); JSON in
and out is the only port; CLI, C ABI/WASM and engine plugins are adapters. There is no
infrastructure (no I/O, clock, network or global state) inside the core.
