# ADR-0011 — Playground on Cloudflare Pages at `seedworks.<PORTFOLIO_DOMAIN>`

- Status: accepted · Date: 2026-11-20

## Context
The ficha said GitHub Pages; protocol §7 and wave-2 §2.4 say Cloudflare Pages under the single
portfolio domain.

## Decision
`make deploy` builds `web/dist` (static: HTML, JS, the 300 KB-class WASM module) and runs
`wrangler pages deploy` with project `seedworks`. Custom domain `seedworks.${PORTFOLIO_DOMAIN}`.
It stops with a clear message when `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` or
`PORTFOLIO_DOMAIN` are missing (`needs-miguel`).

## Consequences
No server, no secrets in the bundle, cost USD 0 (Pages free plan).
