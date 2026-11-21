# Seedworks — every target delegates to tools/task.mjs (Node, no dependencies) so that the same
# commands work on machines without GNU make: `node tools/task.mjs <target>`.
.DEFAULT_GOAL := help
TASK := node tools/task.mjs
.PHONY: help setup doctor build test golden crossdiff lint schemas security ci e2e eval bench report deploy clean up down

help: ## List targets
	@grep -hE '^[a-zA-Z_-]+:.*?## ' $(MAKEFILE_LIST) | awk 'BEGIN{FS=":.*?## "}{printf "  %-10s %s\n", $$1, $$2}'

setup: ## Install pinned toolchains in .tools/, npm deps, pre-push hook
	$(TASK) setup
doctor: ## Explain what is missing (toolchains, keys for deploy/publish)
	$(TASK) doctor
build: ## Build C# and C++
	$(TASK) build
test: ## Unit, property and golden tests (C# + C++)
	$(TASK) test
golden: ## 260 golden cases in C#, C++ and C++->WASM
	$(TASK) golden
crossdiff: ## 10 000 random requests, C# vs C++ (CROSSDIFF_COUNT=n)
	$(TASK) crossdiff
lint: ## dotnet format + TypeScript checks
	$(TASK) lint
schemas: ## Validate fixtures/presets/results against spec/schemas
	$(TASK) schemas
security: ## gitleaks + dependency audit
	$(TASK) security
ci: ## Full local gate (< 10 min), appends devlog/ci.jsonl
	$(TASK) ci
e2e: ## WASM build + golden in Node + playground build + Playwright smoke (1 worker)
	$(TASK) e2e
eval: ## Conformance evaluation: golden x3 runtimes + 100 000-request crossdiff -> evidence/
	$(TASK) eval
bench: ## Benchmarks of both implementations -> bench/results/
	$(TASK) bench
report: ## Regenerate docs/development-report.md from devlog/
	$(TASK) report
deploy: ## Deploy the playground to Cloudflare Pages (needs CLOUDFLARE_* and PORTFOLIO_DOMAIN)
	$(TASK) deploy
clean: ## Remove build outputs
	$(TASK) clean
up: ## Nothing to start: the library has no services (kept for the portfolio convention)
	@echo "Seedworks is a library: no services to start. Try: make golden / cd web && npm run dev"
down: ## Nothing to stop
	@echo "nothing to stop"
