# Handoff — what only Miguel can do

## Estado: CERRADO EN CÓDIGO (2026-12-16)

## Falta (Miguel)
- [ ] Publicar `Trysac.Seedworks` en NuGet — ver `docs/handoff/miguel-checklist.md` punto 1 — requiere tu clave de API de nuget.org
- [ ] Revisar nombre, decisión MIT y post de lanzamiento — ADR-0006 y ADR-0007 — decisiones de Miguel
- [ ] Fase Docker/Linux: matriz GCC/Clang/MSVC, sanitizers y fuzzing — `odd/tasks/docker-phase.md` — Docker solo con candado y autorización; este PC no tiene WSL Ubuntu
- [ ] Vídeo "one recipe, one agent" — fase F7 — lo produce Miguel
- [ ] Visibilidad: el repo es PÚBLICO y se deja así — `portfolio.yaml` ya dice `visibility: public` con `links.repo` — cualquier cambio de visibilidad es decisión de Miguel
- [ ] Revisión independiente (diff-reviewer) — la lanza el agente padre — un subagente no puede lanzar otros
- [ ] CI Linux — ejecutar `make ci` en Linux — este PC no tiene WSL con Ubuntu
- [ ] trivy — instalar y ejecutar `trivy fs .` — no está instalado en este PC
- [ ] Lista de términos del empleador en el historial — buscar con la lista del `.env` del portafolio (no se lee) — solo Miguel la tiene (aquí solo se comprobó `utp` y emails distintos de Miguel)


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
