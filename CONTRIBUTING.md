# Contributing

1. `node tools/task.mjs setup` (pinned toolchains in `.tools/`, npm deps, pre-push hook).
2. Branch `feat/*`, `fix/*` or `docs/*`; conventional commits in English.
3. Behaviour changes start in `spec/ALGORITHMS.md`, then C#, then C++ (see
   `docs/recipes/add-generator.md`).
4. `make ci` must be green (the pre-push hook runs it): build, format, tests with coverage ≥ 90 %,
   golden 260/260 in three runtimes, 10 000-request crossdiff, schemas, playground checks,
   gitleaks and dependency audit.
5. Changing an existing output = major spec version + `algo_version`; say so in the CHANGELOG.
