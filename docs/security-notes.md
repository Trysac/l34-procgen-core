# Security notes (2026-12-16 closure)

| Scanner | Result |
|---|---|
| gitleaks (full history, 38 commits) | no leaks |
| osv-scanner (`web/package-lock.json`, test project NuGet) | no issues |
| `make audit-deps` (inside `make ci`) | NuGet: 0 vulnerable, npm: 0 high |
| semgrep (p/security-audit, p/typescript) over `web tools scripts` | 2 findings, justified below |
| trivy | not run: not installed on this PC (Miguel's item) |

## Justified
- semgrep `detect-child-process` in `tools/task.mjs:42` and `scripts/deploy.mjs:17`: developer task runner and deploy script. The `cmd` argument is always a literal command chosen inside the script (`dotnet`, `zig`, `node`, `npx wrangler`); no request, network or user input reaches it. They are not shipped in the library or the playground.
- Earlier security review of the library and playground: `docs/reviews/security-review.md`; threat model: `docs/security/threat-model.md`.

Employer-term scan: only `utp` and non-Miguel emails were checked. Commits: 36 with the GitHub noreply address of Trysac and 2 with `jmgomezsac@gmail.com`; none with a UTP address.
