#!/usr/bin/env node
// Benchmarks the WebAssembly module in Node with the same parameters as `pgk bench` (size 257).
// Usage: node tools/wasm-bench.mjs <seedworks.wasm> <generator ids...>  → JSON rows on stdout
import { readFileSync } from "node:fs";

const [wasmPath, ...ids] = process.argv.slice(2);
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
    return imp.name === "environ_get" || imp.name === "args_get" ? 0 : 52;
  };
}
const { exports: ex } = await WebAssembly.instantiate(module, imports);
memory = ex.memory;
ex._initialize?.();
const enc = new TextEncoder();
function generate(text) {
  const b = enc.encode(text);
  const p = ex.sw_alloc(b.length + 1);
  new Uint8Array(ex.memory.buffer, p, b.length).set(b);
  const out = ex.sw_generate(p, b.length);
  ex.sw_dealloc(p, b.length + 1);
  ex.sw_free(out);
}
const rows = [];
for (const g of ids) {
  const max = { "path.td_route": 128, "wfc.tiled": 128, "building.floorplan": 32, "dungeon.bsp": 513, "dungeon.graph": 512 }[g] ?? 1025;
  let s = Math.min(Math.max(257, 16), max);
  if (g.startsWith("maze.") && s % 2 === 0) s--;
  const params = { w: s, h: s };
  if (g === "path.td_route") Object.assign(params, { min_len: 2, max_len: Math.floor((s * s) / 2) });
  if (g === "dungeon.graph") params.rooms = 24;
  if (g === "building.floorplan") params.floors = 4;
  const req = (seed) => JSON.stringify({ schema: "procgen-request.v1", generator: g, seed: String(seed), params });
  generate(req(42));
  const iterations = s * s > 100000 ? 7 : 31;
  const t = [];
  for (let i = 0; i < iterations; i++) {
    const t0 = process.hrtime.bigint();
    generate(req(i));
    t.push(Number(process.hrtime.bigint() - t0) / (s * s));
  }
  t.sort((a, b) => a - b);
  const med = t[Math.floor(t.length / 2)];
  rows.push({ impl: "wasm-node", generator: g, w: s, h: s, iterations, ns_per_cell_median: med, ns_per_cell_p95: t[Math.min(t.length - 1, Math.ceil(t.length * 0.95) - 1)], ms_median: (med * s * s) / 1e6, size_requested: 257 });
}
process.stdout.write(JSON.stringify(rows));
