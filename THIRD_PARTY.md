# Third-party software

| Component | Used for | License | Shipped? |
|---|---|---|---|
| Catch2 v3 | C++ tests | BSL-1.0 | no (tests only) |
| xUnit v3, FsCheck 3, Microsoft.Testing.Platform | C# tests | Apache-2.0 / BSD-3 / MIT | no |
| Vite, TypeScript, Vitest, Ajv, json-schema-to-typescript, Playwright | playground build and tests | MIT / Apache-2.0 | no (only the built static files) |
| .NET SDK, Zig (clang/LLVM, libc++), CMake, Ninja | toolchains in `.tools/` | MIT / Apache-2.0 with LLVM exception / BSD-3 / Apache-2.0 | no |
| libc++ / wasi-libc (statically linked into the WASM module) | C++ runtime | Apache-2.0 with LLVM exception / MIT-style | yes (WASM) |

The core libraries have **no runtime dependencies**: C# uses only the BCL, the C++ core only the
standard library. JSON, SHA-256, PNG and Base64 are implemented in the repository
([ADR-0003](docs/adr/0003-own-strict-json-parser.md)). The WFC tilesets, building programs and
presets are original (no material copied from `mxgmn/WaveFunctionCollapse`).
