# ADR-0013 — Canonical JSON as the core API, with a thin typed facade · `revisable-por-miguel`

- Status: accepted (revisable-por-miguel) · Date: 2026-11-20

## Context
L34 §3 sketched typed APIs: C# `record` requests and results with `Span<byte>` layers and
`ArrayPool<T>`, typed overloads (`Maze.Wilson(w, h, seed)`); C++ `sw::Request` by value,
`std::span`, `std::expected`. The determinism contract, however, is defined on the canonical
JSON bytes (hash, golden cases, crossdiff, C ABI, WASM). The architecture review (AR-2) noted the
replacement had no ADR.

## Options
1. Typed request/result object models in both languages, JSON as a serialisation detail.
2. **JSON in, canonical JSON out as the single contract**, plus thin typed helpers where they help.

## Decision
Option 2. The core API is `Procgen.Generate(request) → GenResult(Status, Json, Hash)` in C# and
`sw::generate(json) → {status, json}` in C++ (and the same through the C ABI). On top, C# offers
typed entry points (`Maze.*`, `Maps.*`, `Levels.*`) and `ResultLayers.Decode` for engines; they
produce exactly the same bytes as the JSON request (tested). Allocation work is per grid, not per
cell (single-allocation RLE, pre-sorted keys); `ArrayPool` and zero-allocation guarantees are not
claimed.

## Consequences
- One contract to verify; the hash is always available; adding a parameter never breaks a typed
  signature in two languages.
- Engine code parses JSON once per map (milliseconds) or uses `ResultLayers.Decode`.
- A typed C++ request struct, `std::span` result views and `tl::expected` remain a candidate for
  v1.1 (roadmap) if the Unreal kit needs them.
