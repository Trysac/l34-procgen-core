#!/usr/bin/env node
// Seedworks task runner — the `make` targets implemented in Node (no dependencies), so they run
// the same on the Windows laptops (no GNU make) and on Linux/macOS. `make <target>` delegates here.
//
//   node tools/task.mjs <setup|doctor|build|test|golden|crossdiff|lint|schemas|security|ci|e2e|eval|bench|report|deploy|clean>
//
// Every ci/e2e/eval/load run appends one line to devlog/ci.jsonl (protocol §4.2).
// Parallelism is capped at 2 everywhere (protocol §3.0.4); no daemons are left running.
import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, writeFileSync, appendFileSync, readdirSync, rmSync } from "node:fs";
import { join, dirname, delimiter } from "node:path";
import { fileURLToPath } from "node:url";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const isWin = process.platform === "win32";
const exe = isWin ? ".exe" : "";
const tools = join(root, ".tools");

// Project-local toolchains first on PATH, caches inside .tools (same as tools/env.sh).
const env = { ...process.env };
const localBins = [join(tools, "dotnet"), join(tools, "zig"), join(tools, "cmake", "bin"), join(tools, "ninja")].filter(existsSync);
env.PATH = [...localBins, env.PATH ?? env.Path ?? ""].join(delimiter);
if (isWin) env.Path = env.PATH;
if (existsSync(join(tools, "dotnet"))) env.DOTNET_ROOT = join(tools, "dotnet");
Object.assign(env, {
  DOTNET_CLI_TELEMETRY_OPTOUT: "1", DOTNET_NOLOGO: "1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE: "1",
  DOTNET_CLI_HOME: join(tools, "dotnet-home"), NUGET_PACKAGES: join(tools, "nuget"),
  ZIG_GLOBAL_CACHE_DIR: join(tools, "zig-cache"), ZIG_LOCAL_CACHE_DIR: join(tools, "zig-cache"),
  MSBUILDDISABLENODEREUSE: "1", DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER: "1", UseSharedCompilation: "false",
  PLAYWRIGHT_BROWSERS_PATH: join(tools, "ms-playwright"),
});

const CS_PGK = join(root, "csharp", "src", "Seedworks.Cli", "bin", "Release", "net10.0", "pgk" + exe);
const CPP_DIR = join(root, "cpp");
const CPP_BUILD = join(CPP_DIR, "build");
const CPP_PGK = join(CPP_BUILD, "pgk" + exe);
const WEB = join(root, "web");
const today = new Date(Date.now() - 5 * 3600 * 1000).toISOString().slice(0, 10); // -05:00
const evidenceDir = join(root, "evidence", today);

function sh(cmd, args, opts = {}) {
  const r = spawnSync(cmd, args, { cwd: opts.cwd ?? root, env, stdio: opts.capture ? "pipe" : "inherit", shell: opts.shell ?? false, encoding: "utf8", maxBuffer: 256 * 1024 * 1024 });
  if (r.error) return { code: 127, out: String(r.error), err: "" };
  return { code: r.status ?? 1, out: r.stdout ?? "", err: r.stderr ?? "" };
}

function have(cmd) {
  const r = spawnSync(isWin ? "where" : "which", [cmd], { env, encoding: "utf8" });
  return r.status === 0;
}

const python = have("python3") && !isWin ? "python3" : "python";

// ---------------------------------------------------------------- steps
const results = [];
let tests = { total: 0, failed: 0 };

function step(name, fn) {
  const t0 = Date.now();
  let res;
  try { res = fn(); } catch (e) { res = { ok: false, detail: String(e?.stack ?? e) }; }
  const ms = Date.now() - t0;
  const entry = { name, ok: res.ok, skipped: !!res.skipped, ms, detail: res.detail ?? "" };
  results.push(entry);
  const tag = res.skipped ? "SKIP" : res.ok ? " OK " : "FAIL";
  console.log(`\n[${tag}] ${name} (${(ms / 1000).toFixed(1)} s)${entry.detail ? " — " + entry.detail : ""}`);
  return res.ok;
}

const steps = {
  "build-cs": () => {
    const r = sh("dotnet", ["build", "csharp/Seedworks.sln", "-c", "Release", "-m:2", "-nodeReuse:false", "-warnaserror"]);
    return { ok: r.code === 0 };
  },
  "format-cs": () => {
    const r = sh("dotnet", ["format", "csharp/Seedworks.sln", "--verify-no-changes", "--no-restore", "--severity", "warn"]);
    return { ok: r.code === 0, detail: r.code === 0 ? "" : "run `dotnet format csharp/Seedworks.sln`" };
  },
  "evidence-paths": () => {
    const r = sh(process.execPath, ["tools/check-evidence-paths.mjs"], { capture: true });
    return { ok: r.code === 0, detail: r.code === 0 ? "" : r.out.trim().split("\n").slice(0, 3).join("; ") };
  },
  "test-cs": () => {
    const testExe = join(root, "csharp", "tests", "Seedworks.Tests", "bin", "Release", "net10.0", "Seedworks.Tests" + exe);
    const covDir = join(root, "csharp", "TestResults");
    rmSync(covDir, { recursive: true, force: true });
    const r = sh(testExe, ["--coverage", "--coverage-output-format", "cobertura", "--coverage-output", "coverage.cobertura.xml", "--results-directory", covDir], { capture: true });
    process.stdout.write(r.out.split("\n").slice(-12).join("\n"));
    const m = /total:\s*(\d+)[\s\S]*?(?:con errores|failed):\s*(\d+)/i.exec(r.out) ?? /(?:con errores|failed):\s*(\d+)[\s\S]*?(?:correcto|succeeded):\s*(\d+)/i.exec(r.out);
    let total = 0, failed = 0;
    const f = /(?:con errores|failed):\s*(\d+)/i.exec(r.out), s = /(?:correcto|succeeded):\s*(\d+)/i.exec(r.out);
    if (f && s) { failed = +f[1]; total = +f[1] + +s[1]; } else if (m) { total = +m[1]; failed = +m[2]; }
    tests.total += total; tests.failed += failed;
    const cov = coverage(join(covDir, "coverage.cobertura.xml"), "Seedworks");
    const covOk = cov !== null && cov >= 90;
    return { ok: r.code === 0 && covOk, detail: `${total} tests, ${failed} failed, line coverage Seedworks ${cov?.toFixed(1)} % (gate ≥ 90 %)`, coverage: cov };
  },
  "build-cpp": () => {
    if (!existsSync(join(CPP_DIR, "CMakeLists.txt"))) return { ok: false, detail: "cpp/ not present" };
    const tc = join(CPP_DIR, "cmake", "zig-toolchain.cmake");
    const cfg = ["-S", "cpp", "-B", "cpp/build", "-G", "Ninja", "-DCMAKE_BUILD_TYPE=Release", "-DSEEDWORKS_BUILD_TESTS=ON"];
    if (isWin && existsSync(tc)) cfg.push(`-DCMAKE_TOOLCHAIN_FILE=${tc}`);
    let r = sh("cmake", cfg);
    if (r.code !== 0) return { ok: false };
    r = sh("cmake", ["--build", "cpp/build", "-j", "2"]);
    return { ok: r.code === 0 };
  },
  "test-cpp": () => {
    const r = sh("ctest", ["--test-dir", "cpp/build", "-j", "2", "--output-on-failure"], { capture: true });
    process.stdout.write(r.out.split("\n").slice(-8).join("\n"));
    const m = /(\d+)% tests passed, (\d+) tests failed out of (\d+)/.exec(r.out)
      ?? (() => { const a = /100% tests passed out of (\d+)/.exec(r.out); return a ? [a[0], "100", "0", a[1]] : null; })();
    if (m) { tests.total += +m[3]; tests.failed += +m[2]; }
    return { ok: r.code === 0, detail: m ? `${m[3]} ctest cases, ${m[2]} failed` : "" };
  },
  "golden-cs": () => golden(CS_PGK),
  "golden-cpp": () => golden(CPP_PGK),
  "golden-wasm": () => {
    const wasm = join(CPP_DIR, "build-wasm", "seedworks.wasm");
    if (!existsSync(wasm)) sh("sh", ["cpp/tools/build-wasm.sh"]);
    if (!existsSync(wasm)) return { ok: false, detail: "cpp/build-wasm/seedworks.wasm missing (run cpp/tools/build-wasm.sh)" };
    const r = sh("node", ["tools/wasm-golden.mjs", wasm, "spec/fixtures"], { capture: true });
    process.stdout.write(r.out);
    return { ok: r.code === 0, detail: r.out.trim().split("\n").pop() };
  },
  crossdiff: () => {
    if (!existsSync(CS_PGK) || !existsSync(CPP_PGK)) return { ok: false, detail: "needs both CLIs" };
    const count = process.env.CROSSDIFF_COUNT ?? "10000";
    mkdirSync(join(root, "evidence", "local"), { recursive: true });
    const r = sh(python, ["-I", "tools/crossdiff/crossdiff.py", "--a", CS_PGK, "--b", CPP_PGK, "--count", count, "--seed", String(Date.now() % 100000), "--out", "evidence/local/crossdiff.json"], { capture: true });
    let detail = "";
    try { const j = JSON.parse(readFileSync(join(root, "evidence", "local", "crossdiff.json"), "utf8")); detail = `${j.requests} requests, ${j.disagreements} disagreements`; } catch { /* reported below */ }
    if (r.code !== 0) process.stdout.write(r.out + r.err);
    return { ok: r.code === 0, detail };
  },
  schemas: () => {
    if (!existsSync(join(WEB, "node_modules", "ajv"))) return { ok: false, detail: "web/node_modules missing: run `node tools/task.mjs setup`" };
    const r = sh("node", ["tools/validate-schemas.mjs"], { capture: true });
    process.stdout.write(r.out + r.err);
    return { ok: r.code === 0, detail: r.out.trim().split("\n").pop() };
  },
  manifest: () => {
    const r = sh("node", ["tools/validate-manifest.mjs"], { capture: true });
    process.stdout.write(r.out + r.err);
    if (r.code === 2) return { ok: true, skipped: true, detail: "platform schema checkout not found" };
    return { ok: r.code === 0, detail: r.out.trim() };
  },
  devlog: () => {
    const r = sh(python, ["-I", "tools/devlog-lint.py"], { capture: true });
    process.stdout.write(r.out);
    return { ok: r.code === 0, detail: r.out.trim().split("\n").pop() };
  },
  "web-check": () => {
    if (!existsSync(join(WEB, "package.json"))) return { ok: false, detail: "web/ not present" };
    const r = sh("npm", ["run", "check", "--silent"], { cwd: WEB, shell: isWin });
    return { ok: r.code === 0 };
  },
  "web-test": () => {
    if (!existsSync(join(WEB, "package.json"))) return { ok: false, detail: "web/ not present" };
    const r = sh("npm", ["run", "test", "--silent"], { cwd: WEB, shell: isWin, capture: true });
    process.stdout.write(r.out.split("\n").slice(-8).join("\n"));
    const m = /Tests\s+(\d+) passed(?:.*?(\d+) failed)?/.exec(r.out);
    if (m) { tests.total += +m[1] + +(m[2] ?? 0); tests.failed += +(m[2] ?? 0); }
    return { ok: r.code === 0, detail: m ? `${m[1]} vitest cases` : "" };
  },
  gitleaks: () => {
    if (!have("gitleaks")) return { ok: false, detail: "gitleaks not installed (needed by the pre-push gate)" };
    const r = sh("gitleaks", ["git", "--no-banner", "--redact", "-c", ".gitleaks.toml", "."]);
    return { ok: r.code === 0 };
  },
  "audit-deps": () => {
    const r = sh("dotnet", ["list", "csharp/Seedworks.sln", "package", "--vulnerable", "--include-transitive"], { capture: true });
    const vulnerable = /has the following vulnerable packages/i.test(r.out);
    let detail = vulnerable ? "vulnerable NuGet packages" : "NuGet: 0 vulnerable";
    let ok = r.code === 0 && !vulnerable;
    if (existsSync(join(WEB, "package-lock.json"))) {
      const a = sh("npm", ["audit", "--audit-level=high"], { cwd: WEB, shell: isWin, capture: true });
      ok = ok && a.code === 0;
      detail += a.code === 0 ? ", npm: 0 high" : ", npm audit failed";
    }
    if (!ok) process.stdout.write(r.out);
    return { ok, detail };
  },
};

function golden(pgk) {
  if (!existsSync(pgk)) return { ok: false, detail: `${pgk} missing` };
  const r = sh(pgk, ["check", "spec/fixtures"], { capture: true });
  process.stdout.write(r.out + r.err.split("\n").slice(0, 20).join("\n"));
  return { ok: r.code === 0, detail: r.out.trim() };
}

function coverage(file, pkg) {
  if (!existsSync(file)) return null;
  const xml = readFileSync(file, "utf8");
  const re = new RegExp(`<package[^>]*name="${pkg}"[^>]*line-rate="([0-9.]+)"`);
  const m = re.exec(xml) ?? /<coverage[^>]*line-rate="([0-9.]+)"/.exec(xml);
  return m ? parseFloat(m[1]) * 100 : null;
}

function run(names) {
  for (const n of names) {
    if (!steps[n]) throw new Error(`unknown step ${n}`);
    step(n, steps[n]);
  }
}

function gitInfo() {
  const b = sh("git", ["rev-parse", "--abbrev-ref", "HEAD"], { capture: true }).out.trim();
  const s = sh("git", ["rev-parse", "--short", "HEAD"], { capture: true }).out.trim();
  return { branch: b, sha: s };
}

function isoNow() {
  const d = new Date(Date.now() - 5 * 3600 * 1000);
  return d.toISOString().replace(/\.\d{3}Z$/, "-05:00");
}

function record(target, t0) {
  const failed = results.filter((r) => !r.ok && !r.skipped);
  const { branch, sha } = gitInfo();
  const line = {
    schema: "devlog.v1", type: "ci", at: isoNow(), branch, sha, target,
    conclusion: failed.length ? "failure" : "success",
    minutes: Math.round(((Date.now() - t0) / 60000) * 100) / 100,
    failed_step: failed[0]?.name ?? null, tests_total: tests.total, tests_failed: tests.failed,
    steps: results.map((r) => ({ name: r.name, ok: r.ok, skipped: r.skipped, seconds: Math.round(r.ms / 100) / 10 })),
  };
  appendFileSync(join(root, "devlog", "ci.jsonl"), JSON.stringify(line) + "\n");
  mkdirSync(join(root, "evidence", "local"), { recursive: true });
  writeFileSync(join(root, "evidence", "local", `${target}-summary.json`), JSON.stringify({ ...line, details: results }, null, 1) + "\n");
  console.log(`\n${target}: ${line.conclusion} in ${line.minutes} min — ${results.length - failed.length}/${results.length} steps ok, ${tests.total} tests, ${tests.failed} failed`);
  return failed.length ? 1 : 0;
}

// ---------------------------------------------------------------- targets
const CI_STEPS = ["build-cs", "format-cs", "evidence-paths", "test-cs", "golden-cs", "build-cpp", "test-cpp", "golden-cpp", "crossdiff", "golden-wasm", "schemas", "manifest", "devlog", "web-check", "web-test", "gitleaks", "audit-deps"];

const targets = {
  setup() {
    let r = sh("node", ["tools/bootstrap.mjs"]);
    if (r.code !== 0) return r.code;
    sh("git", ["config", "core.hooksPath", ".githooks"]);
    if (existsSync(join(WEB, "package.json"))) {
      r = sh("npm", ["ci", "--no-fund", "--no-audit"], { cwd: WEB, shell: isWin });
      if (r.code !== 0) return r.code;
    }
    r = sh("dotnet", ["restore", "csharp/Seedworks.sln"]);
    console.log("setup done: toolchains in .tools/, pre-push hook enabled (.githooks/pre-push runs the ci target)");
    return r.code;
  },
  doctor() {
    const rows = [];
    const check = (name, ok, fix) => rows.push(`${ok ? "ok  " : "MISS"} ${name}${ok ? "" : "  → " + fix}`);
    check(".NET SDK 10 (.tools/dotnet)", existsSync(join(tools, "dotnet", "dotnet" + exe)), "node tools/task.mjs setup");
    check("Zig 0.17.1 (C++20/WASM compiler)", existsSync(join(tools, "zig", "zig" + exe)) || have("zig"), "node tools/task.mjs setup");
    check("CMake + Ninja", (existsSync(join(tools, "cmake")) && existsSync(join(tools, "ninja"))) || (have("cmake") && have("ninja")), "node tools/task.mjs setup");
    check("Python 3.12+ (crossdiff, fixtures)", have(python), "install Python 3.12+");
    check("Node 22+ (playground, task runner)", +process.versions.node.split(".")[0] >= 22, "install Node 22");
    check("gitleaks (pre-push secret scan)", have("gitleaks"), "winget install Gitleaks.Gitleaks");
    check("web/node_modules (playground build, schema validation)", existsSync(join(WEB, "node_modules")), "node tools/task.mjs setup");
    check("PORTFOLIO_DOMAIN (deploy only)", !!process.env.PORTFOLIO_DOMAIN, "needs-miguel: set it once the portfolio domain exists");
    check("CLOUDFLARE_API_TOKEN + CLOUDFLARE_ACCOUNT_ID (deploy only)", !!process.env.CLOUDFLARE_API_TOKEN && !!process.env.CLOUDFLARE_ACCOUNT_ID, "needs-miguel: see docs/handoff/miguel-checklist.md");
    check("NUGET_API_KEY (publish only)", !!process.env.NUGET_API_KEY, "needs-miguel: see docs/handoff/miguel-checklist.md");
    console.log(rows.join("\n"));
    console.log("\nDocker is not used by this project (pure library + static playground).");
    return 0;
  },
  build() { run(["build-cs", "build-cpp"]); return results.some((r) => !r.ok) ? 1 : 0; },
  test() { run(["build-cs", "test-cs", "build-cpp", "test-cpp"]); return results.some((r) => !r.ok) ? 1 : 0; },
  golden() { run(["golden-cs", "golden-cpp", "golden-wasm"]); return results.some((r) => !r.ok) ? 1 : 0; },
  crossdiff() { run(["crossdiff"]); return results.some((r) => !r.ok) ? 1 : 0; },
  lint() { run(["format-cs", "evidence-paths", "web-check"]); return results.some((r) => !r.ok) ? 1 : 0; },
  schemas() { run(["schemas"]); return results.some((r) => !r.ok) ? 1 : 0; },
  security() { run(["gitleaks", "audit-deps"]); return results.some((r) => !r.ok) ? 1 : 0; },
  ci() {
    const t0 = Date.now();
    run(CI_STEPS);
    return record("ci", t0);
  },
  e2e() {
    const t0 = Date.now();
    step("wasm-build", () => ({ ok: sh("sh", ["cpp/tools/build-wasm.sh"]).code === 0 }));
    run(["golden-wasm"]);
    step("web-build", () => ({ ok: sh("npm", ["run", "build"], { cwd: WEB, shell: isWin }).code === 0 }));
    step("playwright-smoke", () => {
      const r = sh("npx", ["playwright", "test", "--workers=1", "--reporter=line"], { cwd: WEB, shell: isWin, capture: true });
      process.stdout.write(r.out.split("\n").slice(-15).join("\n"));
      const m = /(\d+) passed/.exec(r.out);
      if (m) tests.total += +m[1];
      return { ok: r.code === 0, detail: m ? `${m[1]} passed` : "" };
    });
    step("lighthouse", () => {
      const r = sh("node", ["tools/lighthouse.mjs"], { capture: true });
      process.stdout.write(r.out + r.err);
      return { ok: r.code === 0, detail: r.out.trim().split("\n").pop() };
    });
    const code = record("e2e", t0);
    saveEvidence("e2e");
    return code;
  },
  eval() {
    // Conformance evaluation (this library has no model at runtime): golden 260 x 3 runtimes +
    // a large crossdiff. EVAL_CROSSDIFF overrides the count (default 100 000).
    const t0 = Date.now();
    run(["golden-cs", "golden-cpp", "golden-wasm"]);
    step("crossdiff-large", () => {
      const count = process.env.EVAL_CROSSDIFF ?? "100000";
      mkdirSync(evidenceDir, { recursive: true });
      const r = sh(python, ["-I", "tools/crossdiff/crossdiff.py", "--a", CS_PGK, "--b", CPP_PGK, "--count", count, "--seed", "20261120", "--out", join("evidence", today, "crossdiff.json")], { capture: true });
      let detail = "";
      try { const j = JSON.parse(readFileSync(join(evidenceDir, "crossdiff.json"), "utf8")); detail = `${j.requests} requests, ${j.disagreements} disagreements`; } catch { /* below */ }
      return { ok: r.code === 0, detail };
    });
    const code = record("eval", t0);
    saveEvidence("eval");
    return code;
  },
  bench() {
    const r = sh("node", ["tools/bench.mjs"]);
    return r.code;
  },
  report() {
    return sh("node", ["scripts/devlog-report.mjs"]).code;
  },
  deploy() {
    return sh("node", ["scripts/deploy.mjs"]).code;
  },
  clean() {
    for (const d of ["cpp/build", "cpp/build-wasm", "web/dist", "csharp/TestResults"]) rmSync(join(root, d), { recursive: true, force: true });
    sh("dotnet", ["clean", "csharp/Seedworks.sln", "-v", "q"]);
    return 0;
  },
};

function saveEvidence(target) {
  mkdirSync(evidenceDir, { recursive: true });
  const src = join(root, "evidence", "local", `${target}-summary.json`);
  if (existsSync(src)) writeFileSync(join(evidenceDir, `${target}-summary.json`), readFileSync(src));
}

const target = process.argv[2] ?? "ci";
if (!targets[target]) {
  console.error(`unknown target '${target}'. Targets: ${Object.keys(targets).join(", ")}`);
  process.exit(2);
}
const code = targets[target]();
if (target === "ci" && process.argv.includes("--save-evidence")) saveEvidence("ci");
// Make sure no build server survives (16 GB laptop, protocol §3.0.4).
if (["ci", "build", "test", "e2e", "eval"].includes(target) && existsSync(join(tools, "dotnet"))) sh("dotnet", ["build-server", "shutdown"], { capture: true });
process.exit(code);
