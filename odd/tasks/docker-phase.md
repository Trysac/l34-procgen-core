# Docker / Linux phase

Objective: the parts of the ficha that need Linux or containers, run in one window when authorised.
Branch: `main`
Delivery: evidence/<date>/ after the run
Runner: `node tools/task.mjs eval`

## Specs
- S1 L34 §6 CI matrix: ubuntu/windows/macos × {C#, C++ GCC 13 / Clang 18 / MSVC 17}
- S2 L34 §7 sanitizers and fuzzing: ASan + UBSan on Linux, `/analyze` on MSVC, libFuzzer 10 min per target
- S3 L34 §7 crossdiff nightly: 1 000 000 requests

## Tasks
| ID | Task | Specs | Route | Status | Commit |
|---|---|---|---|---|---|
| T1 | Build and golden on Linux with GCC 13 and Clang 18 (container gcc:13 / silkeh/clang:18) | S1 | user | needs-miguel (authorise Docker; RAM estimate: 2 GB) | |
| T2 | ASan + UBSan run of ctest and golden on Linux | S2 | user | needs-miguel (authorise Docker; RAM estimate: 3 GB) | |
| T3 | libFuzzer targets (request parser, each generator) 10 min each | S2 | user | needs-miguel (authorise Docker; RAM estimate: 2 GB, 1 CPU-hour) | |
| T4 | MSVC 17 build + /analyze (Windows with Build Tools, or a CI runner) | S1, S2 | user | needs-miguel (install VS Build Tools or provide a runner; RAM estimate: 4 GB) | |
| T5 | macOS build and golden (Apple clang) | S1 | user | needs-miguel (a Mac or a macOS runner) | |
| T6 | Crossdiff 1 000 000 requests (CROSSDIFF_COUNT=1000000 make crossdiff, ~25 min) | S3 | user | needs-miguel (run when the PC is idle; RAM estimate: 1 GB) | |
