#!/usr/bin/env node
// make bench: runs `pgk bench` of both implementations (and the WASM module in Node) for every
// generator at 33², 257² and the limit size, then writes bench/results/<date>-<impl>.json and the
// combined bench/results/latest.json read by the compare page and the docs (R4 §7).
import { spawnSync } from "node:child_process";
import { existsSync, mkdirSync, readFileSync, writeFileSync, readdirSync, statSync } from "node:fs";
import { gzipSync } from "node:zlib";
import { join, dirname, extname } from "node:path";
import { fileURLToPath } from "node:url";
import os from "node:os";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const exe = process.platform === "win32" ? ".exe" : "";
const env = { ...process.env, DOTNET_ROOT: join(root, ".tools", "dotnet") };
const impls = {
  csharp: join(root, "csharp/src/Seedworks.Cli/bin/Release/net10.0/pgk" + exe),
  cpp: join(root, "cpp/build/pgk" + exe),
};
const sizes = (process.env.BENCH_SIZES ?? "33,257,1025").split(",").map(Number);
const date = new Date(Date.now() - 5 * 3600 * 1000).toISOString().slice(0, 10);
const outDir = join(root, "bench", "results");
mkdirSync(outDir, { recursive: true });

const anyCli = Object.values(impls).find((p) => existsSync(p));
if (!anyCli) { console.error("no pgk built: run node tools/task.mjs build"); process.exit(1); }
const ids = (spawnSync(anyCli, ["list"], { env, encoding: "utf8" }).stdout ?? "").split("\n").map((s) => s.trim()).filter(Boolean);
const all = [];
for (const [impl, pgk] of Object.entries(impls)) {
  if (!existsSync(pgk)) { console.warn(`skip ${impl}: ${pgk} missing`); continue; }
  const rows = [];
  for (const g of ids) {
    for (const s of sizes) {
      const r = spawnSync(pgk, ["bench", "--generator", g, "--size", String(s)], { env, encoding: "utf8" });
      if (r.status !== 0) { console.error(`${impl} ${g} ${s}: ${r.stderr}`); continue; }
      const row = JSON.parse(r.stdout.trim().split("\n").pop());
      row.size_requested = s;
      rows.push(row);
      console.log(`${impl.padEnd(6)} ${g.padEnd(20)} ${String(row.w).padStart(4)}²  ${row.ns_per_cell_median.toFixed(1).padStart(9)} ns/cell  ${row.ms_median.toFixed(2).padStart(9)} ms`);
    }
  }
  writeFileSync(join(outDir, `${date}-${impl}.json`), JSON.stringify({ date, impl, machine: machine(), rows }, null, 1) + "\n");
  all.push(...rows);
}

// WASM in Node, same parameters as `pgk bench` (only the 257 size: it is the comparison column).
const wasm = join(root, "cpp/build-wasm/seedworks.wasm");
if (existsSync(wasm)) {
  const r = spawnSync("node", [join(root, "tools/wasm-bench.mjs"), wasm, ...ids], { encoding: "utf8" });
  if (r.status === 0) {
    const rows = JSON.parse(r.stdout);
    writeFileSync(join(outDir, `${date}-wasm-node.json`), JSON.stringify({ date, impl: "wasm-node", machine: machine(), rows }, null, 1) + "\n");
    all.push(...rows);
  } else console.error(r.stderr);
}

const loc = (dir, exts) => walk(join(root, dir)).filter((f) => exts.includes(extname(f)) && !/[\\/](tests?|bin|obj|build[^\\/]*|_deps)[\\/]/.test(f))
  .reduce((n, f) => n + readFileSync(f, "utf8").split("\n").filter((l) => l.trim() && !l.trim().startsWith("//")).length, 0);
const size = (p) => (existsSync(p) ? statSync(p).size : null);
const dll = join(root, "csharp/src/Seedworks/bin/Release/netstandard2.1/Seedworks.dll");
const fmtKB = (n) => (n === null ? "n/a" : `${(n / 1024).toFixed(1)} KB`);
const latest = {
  date,
  machine: machine(),
  rows: all.filter((r) => r.size_requested === 257 || r.impl === "wasm-node"),
  all,
  size: {
    "C# library (lines, no tests)": String(loc("csharp/src/Seedworks", [".cs"])),
    "C++ library (lines, no tests)": String(existsSync(join(root, "cpp")) ? loc("cpp/src", [".cpp", ".hpp", ".h"]) + loc("cpp/include", [".hpp", ".h"]) : 0),
    "Seedworks.dll (netstandard2.1)": fmtKB(size(dll)),
    "seedworks.wasm (raw / gzip)": existsSync(wasm) ? `${fmtKB(size(wasm))} / ${fmtKB(gzipSync(readFileSync(wasm), { level: 9 }).length)}` : "n/a",
  },
  conformance: conformance(),
};
writeFileSync(join(outDir, "latest.json"), JSON.stringify(latest, null, 1) + "\n");
console.log(`wrote bench/results/latest.json (${all.length} rows)`);

function machine() {
  return `${os.cpus()[0]?.model.trim()} · ${Math.round(os.totalmem() / 2 ** 30)} GB · ${os.platform()} ${os.release()}`;
}
function walk(d) {
  if (!existsSync(d)) return [];
  return readdirSync(d, { withFileTypes: true }).flatMap((e) => (e.isDirectory() ? walk(join(d, e.name)) : [join(d, e.name)]));
}
function conformance() {
  const ev = join(root, "evidence");
  if (!existsSync(ev)) return {};
  const days = readdirSync(ev).filter((d) => /^\d{4}-\d{2}-\d{2}$/.test(d)).sort();
  for (const d of days.reverse()) {
    const f = join(ev, d, "eval-summary.json");
    if (!existsSync(f)) continue;
    const s = JSON.parse(readFileSync(f, "utf8"));
    const out = { "Evaluated": d };
    for (const st of s.details ?? []) out[st.name] = st.detail || (st.ok ? "ok" : "failed");
    return out;
  }
  return {};
}
