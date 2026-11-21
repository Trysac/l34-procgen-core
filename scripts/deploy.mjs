#!/usr/bin/env node
// make deploy: build the static playground and publish it to Cloudflare Pages
// (project "seedworks", served at https://seedworks.${PORTFOLIO_DOMAIN}). Stops before uploading
// when a setting is missing (protocol §7). Never run by CI; Miguel runs it once the account exists.
import { spawnSync } from "node:child_process";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const missing = ["CLOUDFLARE_API_TOKEN", "CLOUDFLARE_ACCOUNT_ID", "PORTFOLIO_DOMAIN"].filter((k) => !process.env[k]);
if (missing.length) {
  console.error(`deploy stopped: set ${missing.join(", ")} (see docs/handoff/miguel-checklist.md). Nothing was uploaded.`);
  process.exit(3);
}
const shell = process.platform === "win32";
const run = (cmd, args, cwd) => {
  const r = spawnSync(cmd, args, { cwd, stdio: "inherit", shell });
  if (r.status !== 0) process.exit(r.status ?? 1);
};
run("npm", ["run", "build"], join(root, "web"));
run("npx", ["--yes", "wrangler@4", "pages", "deploy", "dist", "--project-name", "seedworks", "--branch", "main"], join(root, "web"));
console.log(`deployed: add the custom domain seedworks.${process.env.PORTFOLIO_DOMAIN} to the Pages project if not done yet`);
