# Runbook: credential leak

Goal: a leaked key is useless within 15 minutes (doc 00 §5.5 bis item 5). This project only
holds **virtual keys** of the portfolio-platform gateway; provider keys live in the platform
(see its `llm-gateway/docs/runbook-credential-leak.md`).

1. **Revoke (< 15 min).** In the platform: `llm-gateway/keys/create_project_keys.sh l34-procgen-core --rotate`
   (deletes and recreates the `dev`/`demo`/`ci` keys). `PLATFORM_READ_TOKEN` (read access to
   the private platform repository): regenerate it in GitHub (Settings → Developer settings →
   Fine-grained tokens), then update the Actions secret of every repository that uses it and
   your user environment variable (procedure in the platform's
   `llm-gateway/docs/runbook-credential-leak.md`, step 2d). Other tokens (chat bots): revoke
   in the issuing console.
2. **Replace.** Put the new key in `.env` (local) and in the repository/hosting secret store
   (CI `ci` key). Restart: `make down && make up`.
3. **Review spend and logs.** Grafana "Gateway Spend" for `l34-procgen-core-*` keys since the
   exposure; LiteLLM spend logs; provider usage pages (platform owner).
4. **Remove the secret from history** if it was committed (git filter-repo), then force-push
   only after agreement; the key is already revoked, so this is hygiene, not the fix.
5. **Open an incident** (Tideline when available) with timeline, exposure window and spend.
6. **Prevent.** Add a gitleaks rule or allow-list fix if the scanner missed it.
