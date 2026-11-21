# ADR-0004 — WebAssembly through `wasm32-wasi` (Zig/clang) with a C ABI, not Emscripten/embind

- Status: accepted · Date: 2026-11-20

## Context
The ficha asked for Emscripten + `embind`. Emscripten needs emsdk (≈ 1 GB, Python, its own
LLVM) — heavy on a 16 GB laptop with no global installs. The core performs no I/O.

## Decision
Compile the same C++20 sources with `zig c++ -target wasm32-wasi -mexec-model=reactor` and export
a 5-function C ABI (`sw_alloc`, `sw_dealloc`, `sw_generate`, `sw_hash`, `sw_free`). The browser
and Node hosts pass inert WASI stubs (every call returns ENOSYS). A typed TS wrapper
(`web/src/engine.ts`) plays the role of embind.

## Consequences
- One compiler for native and WASM, no extra toolchain; the module has no JS glue to ship.
- Strings cross the boundary as UTF-8 bytes in linear memory (cheap; requests ≤ 64 KB).
- If a consumer needs embind-style classes, a thin Emscripten build can be added later from the
  same sources (`odd/tasks/l34-procgen-core.md`, roadmap).
