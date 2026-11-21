# Runbooks

## A golden case fails after a change
1. `pgk check spec/fixtures` on both CLIs — which runtime(s) fail?
2. Both fail → the change altered outputs: either revert, or bump the spec major version, keep
   the old algorithm under `algo_version`, regenerate fixtures and document it in the CHANGELOG.
3. Only one fails → implementation bug: `pgk gen` the failing request in both and diff the JSON
   (`spec/fixtures/full/` has readable references for the small cases).

## Crossdiff reports a disagreement
The tool already shrank it into `evidence/local/crossdiff-found.jsonl`; after deciding, copy the
request to `spec/fixtures/regressions.jsonl` (crossdiff runs that file first, every time). Read the spec section of
that generator first: if two readings are possible, fix the text (spec bug, `category: spec` in
`devlog/errors.jsonl`), then the code. Add the request as a regression test in both languages.

## The playground shows "Could not load the WebAssembly core"
Rebuild with `sh cpp/tools/build-wasm.sh` then `cd web && npm run build`; check that the module
exports `sw_generate` (`node tools/wasm-golden.mjs cpp/build-wasm/seedworks.wasm spec/fixtures`).

## Rollback of the playground
`npx wrangler pages deployment list --project-name seedworks`, then promote the previous
deployment in the Cloudflare dashboard (static site: no data to migrate).

## Leaked credential
See [credential-leak.md](credential-leak.md): the project holds none; the only secrets are
Miguel's Cloudflare and NuGet tokens, which live in his shell and never in the repository.
