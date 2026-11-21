# Handoff — what only Miguel can do

Everything else is done and verified locally. Items are ordered; each has where, why and how to
verify.

## Keys and accounts
1. **NuGet API key** (publish `Trysac.Seedworks`).
   Where: nuget.org → API keys (scope: push, glob `Trysac.*`); optionally reserve the `Trysac.`
   prefix. Why: package distribution for Unity/servers.
   Do: `$env:NUGET_API_KEY="…"; .\.tools\dotnet\dotnet pack csharp/src/Seedworks -c Release -o out; .\.tools\dotnet\dotnet nuget push out\Trysac.Seedworks.1.0.0.nupkg --api-key $env:NUGET_API_KEY --source https://api.nuget.org/v3/index.json`
   Verify: `https://www.nuget.org/packages/Trysac.Seedworks`.
2. **Cloudflare account + API token** (Pages: Edit) and **account id**.
   Do: set `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` in your shell (never in the repo).
   Verify: `node tools/task.mjs doctor` shows both as ok.

## Deploy
3. **Portfolio domain** (single domain for the whole portfolio, managed in Cloudflare).
   Do: `$env:PORTFOLIO_DOMAIN="<domain>"; node tools/task.mjs deploy` (builds `web/dist`, runs
   `npx wrangler pages deploy web/dist --project-name seedworks`), then add the custom domain
   `seedworks.<domain>` to the Pages project.
   Verify: `https://seedworks.<domain>/?g=maze.wilson&seed=42` shows the maze and "Verify hash"
   says "matches spec/fixtures ✓". Then set the repo *Website*:
   `gh repo edit Trysac/l34-procgen-core --homepage https://seedworks.<domain>`.
4. **GitHub Release binaries** (optional): `gh release upload v1.0.0 <pgk binaries>` after
   building them on each OS (see `odd/tasks/docker-phase.md` for Linux/macOS).

## Reviews (`revisable-por-miguel`)
5. Name "Seedworks" and NuGet id `Trysac.Seedworks` — [ADR-0007](../adr/0007-name-and-package-ids.md).
6. Algorithms published under MIT — [ADR-0006](../adr/0006-open-algorithms-mit.md).
7. Toolchain choice (clang via Zig on Windows; MSVC untested) — [ADR-0002](../adr/0002-project-local-toolchains.md).
8. Launch post text for Resonar (`docs/pitch.md` → "Launch post") and the Hub card (`portfolio.yaml`, `draft: true`).
9. Authorise the Docker/Linux phase when the PC allows it: `odd/tasks/docker-phase.md`.
