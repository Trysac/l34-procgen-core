# Security policy

Seedworks parses untrusted JSON (CLI files, WASM calls from web pages) and must never crash,
hang or read outside its inputs.

- Hard limits: request ≤ 64 KB, JSON depth ≤ 16, grid ≤ 1025², WFC backtracks ≤ 100 000, TD
  search budget 100 000 expansions per attempt; violations become `invalid_params`.
- No network, no file access in the cores; the CLI only reads/writes the paths it is given.
- Fuzzing: 5 % of every crossdiff run is hostile input (truncated JSON, deep nesting, wrong
  types, bad seeds); libFuzzer targets on Linux are listed in `odd/tasks/docker-phase.md`.
- Secrets: none are needed to build or run; `gitleaks` runs in the pre-push gate.

Report a vulnerability privately through GitHub Security Advisories on this repository.
Threat model: [docs/security/threat-model.md](docs/security/threat-model.md).
