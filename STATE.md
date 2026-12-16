# Seedworks — state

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


Last update: 2026-11-22 (v1.0.3: playground CSP allows Cloudflare Web Analytics; v1.0.2: playground live at https://seedworks.josemiguelgomez.dev; private repository; only needs-miguel items remain)
Phase: F6 — Released v1.0.0; waiting on Miguel for publishing and the Linux phase

## Waiting on Miguel
- Publish NuGet `Trysac.Seedworks` with his API key (since 2026-11-20; ref odd/tasks/b3-csharp-core.md T8)
- Domain + Cloudflare token to deploy the playground at seedworks.<domain> (since 2026-11-20; ref odd/tasks/b5-wasm-playground.md T6)
- Review name, MIT decision and launch post (since 2026-11-20; ref odd/tasks/b8-review.md T5)
- Authorise the Docker/Linux phase: GCC/Clang/MSVC matrix, sanitizers, fuzzing (since 2026-11-20; ref odd/tasks/docker-phase.md)
- Video "one recipe, one agent" when phase F7 starts (since 2026-11-20; ref odd/tasks/b7-docs.md T8)

## Blocked
none

## Next step
- Miguel: items of docs/handoff/miguel-checklist.md (NuGet key, Cloudflare + domain, reviews, Docker/Linux phase).

## Blocks
| Block | Content | Status | Verify |
|---|---|---|---|
| B1 | Executable spec: ALGORITHMS.md, schemas, 260 golden, tilesets, presets | done | `node tools/task.mjs schemas` |
| B2 | C++20 core from the spec alone (independent agent), CLI, Catch2, WASM | done (260/260 first build) | `node tools/task.mjs golden` |
| B3 | C# core (netstandard2.1 + net10.0), CLI, xUnit + FsCheck | done (334 tests) | `node tools/task.mjs test` |
| B4 | Crossdiff and hash closure | done (0 disagreements) | `node tools/task.mjs crossdiff` |
| B5 | WASM + playground + compare page | done | `node tools/task.mjs e2e` |
| B6 | Bench and comparison | done (bench/results, docs/evaluation/performance.md) | `node tools/task.mjs bench` |
| B7 | Docs, README, Hub manifest, development report | done | `node tools/task.mjs report` |
| B8 | Independent reviews, v1.0.0, public repository | done (3 reviews, 34 findings resolved) | `node tools/task.mjs ci` |
| DP | Docker/Linux phase (matrix, sanitizers, fuzzing) | needs-miguel (authorise Docker) | see odd/tasks/docker-phase.md |
