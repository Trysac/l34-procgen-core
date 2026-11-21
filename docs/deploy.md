# Deploy

The only deployable is the static playground (`web/dist`: two HTML pages, JS, the WASM module).
There is no server and no secret in the bundle.

| Target | How | Needs |
|---|---|---|
| Cloudflare Pages (default) | `node tools/task.mjs deploy` → `wrangler pages deploy web/dist --project-name seedworks` | `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID`, `PORTFOLIO_DOMAIN` |
| Custom domain | Pages project → Custom domains → `seedworks.${PORTFOLIO_DOMAIN}` (proxied DNS) | domain in Cloudflare |
| NuGet | `dotnet pack` + `dotnet nuget push` (see handoff) | `NUGET_API_KEY` |
| GitHub Releases | `gh release create v1.0.0` with `pgk` binaries | — |

The script stops before uploading when a variable is missing and prints what to set. Rollback:
`wrangler pages deployment list --project-name seedworks` then promote the previous deployment.
Cost: USD 0 (Pages free plan, static assets only).
