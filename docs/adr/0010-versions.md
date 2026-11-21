# ADR-0010 — Versions (latest stable on 2026-11-20)

- Status: accepted · Date: 2026-11-20

| Component | Version | Note |
|---|---|---|
| .NET SDK | 10.0.404 | targets `netstandard2.1` (Unity 6) and `net10.0` |
| C# | latest (14) | records, file-scoped namespaces |
| C++ | C++20 | `std::span`; no exceptions on the generation path |
| Zig (clang/libc++) | 0.17.1 | native and `wasm32-wasi` |
| CMake / Ninja | 4.5.1 / 1.13.2 | |
| xUnit v3 / FsCheck | 4.0.3 / 3.6.0 | Microsoft.Testing.Platform runner (.NET 10 SDK) |
| Catch2 | v3 (pinned tag in CMake) | test-only |
| Node | 22 | task runner, playground tooling |
| TypeScript / Vite / Vitest | 7.0 / 8.3 / 5.1 | playground |
| Playwright | 1.65 | smoke test, 1 worker |

BenchmarkDotNet (ficha §9, "version to verify") is replaced by the `pgk bench` command that both
implementations share (same parameters, same timing method), so the numbers are comparable;
BenchmarkDotNet can be added for C#-only micro-benchmarks later.
