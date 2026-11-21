#!/usr/bin/env node
// Runs every golden case of spec/fixtures through the WebAssembly build in Node 22 (no deps).
// Usage: node tools/wasm-golden.mjs <seedworks.wasm> <fixtures-dir>
import { readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { join } from "node:path";

const [wasmPath, dir] = process.argv.slice(2);
const module = await WebAssembly.compile(readFileSync(wasmPath));
let memory;
const imports = {};
for (const imp of WebAssembly.Module.imports(module)) {
  if (imp.kind !== "function") continue;
  imports[imp.module] ??= {};
  imports[imp.module][imp.name] = (...a) => {
    if (imp.name === "environ_sizes_get" || imp.name === "args_sizes_get") {
      const v = new DataView(memory.buffer); v.setUint32(a[0], 0, true); v.setUint32(a[1], 0, true); return 0;
    }
    if (imp.name === "environ_get" || imp.name === "args_get") return 0;
    if (imp.name === "proc_exit") throw new Error("proc_exit " + a[0]);
    return 52;
  };
}
const { exports: ex } = await WebAssembly.instantiate(module, imports);
memory = ex.memory;
ex._initialize?.();
const enc = new TextEncoder(), dec = new TextDecoder();
function generate(text) {
  const b = enc.encode(text);
  const p = ex.sw_alloc(b.length + 1);
  new Uint8Array(ex.memory.buffer, p, b.length).set(b);
  const out = ex.sw_generate(p, b.length);
  ex.sw_dealloc(p, b.length + 1);
  const m = new Uint8Array(ex.memory.buffer);
  let e = out; while (m[e] !== 0) e++;
  const s = dec.decode(m.subarray(out, e));
  ex.sw_free(out);
  return s;
}
const canonical = (v) => Array.isArray(v) ? "[" + v.map(canonical).join(",") + "]"
  : v && typeof v === "object" ? "{" + Object.keys(v).sort().map((k) => JSON.stringify(k) + ":" + canonical(v[k])).join(",") + "}" : JSON.stringify(v);
let pass = 0, fail = 0;
const t0 = Date.now();
for (const line of readFileSync(join(dir, "golden.jsonl"), "utf8").split("\n")) {
  if (!line) continue;
  const c = JSON.parse(line);
  const h = createHash("sha256").update(generate(canonical(c.request))).digest("hex");
  if (h === c.hash) pass++; else { fail++; console.error(`FAIL ${c.id}`); }
}
console.log(`golden (wasm, ${((Date.now() - t0) / 1000).toFixed(1)} s): ${pass}/${pass + fail} passed`);
process.exit(fail ? 1 : 0);
