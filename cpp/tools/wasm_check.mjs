// Node 22 check of cpp/build-wasm/seedworks.wasm.
// Usage: node cpp/tools/wasm_check.mjs [--wasi] [generator] [seed]
//   default: inert WASI stubs (every call returns ENOSYS=52, args/environ sizes = 0), as the web
//            playground provides; --wasi: node:wasi preview1.
//   --golden: also run every case of spec/fixtures/golden.jsonl through the module.
// Prints the import list, then "<generator> <seed> <sha256-of-result> <status>".
import { readFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';

const args = process.argv.slice(2);
const useWasi = args.includes('--wasi');
const golden = args.includes('--golden');
const [generator = 'maze.wilson', seed = '42'] = args.filter((a) => !a.startsWith('--'));
const url = new URL('../build-wasm/seedworks.wasm', import.meta.url);
const module = await WebAssembly.compile(await readFile(url));

let memory;
let imports;
let wasi;
if (useWasi) {
  const { WASI } = await import('node:wasi');
  wasi = new WASI({ version: 'preview1', args: [], env: {} });
  imports = wasi.getImportObject();
} else {
  const stubs = {};
  for (const imp of WebAssembly.Module.imports(module)) {
    if (imp.module !== 'wasi_snapshot_preview1') throw new Error(`unexpected import ${imp.module}.${imp.name}`);
    stubs[imp.name] = (...a) => {
      if (imp.name === 'args_sizes_get' || imp.name === 'environ_sizes_get') {
        const v = new DataView(memory.buffer);
        v.setUint32(a[0], 0, true);
        v.setUint32(a[1], 0, true);
        return 0;
      }
      return 52;
    };
  }
  imports = { wasi_snapshot_preview1: stubs };
}
console.log('imports:', WebAssembly.Module.imports(module).map((i) => i.name).join(', ') || '(none)');
console.log('exports:', WebAssembly.Module.exports(module).map((e) => e.name).join(', '));
const instance = await WebAssembly.instantiate(module, imports);
const ex = instance.exports;
memory = ex.memory;
if (useWasi) wasi.initialize(instance);
else ex._initialize();

const enc = new TextEncoder();
const dec = new TextDecoder();
function call(fn, text) {
  const bytes = enc.encode(text);
  const p = ex.sw_alloc(bytes.length);
  new Uint8Array(memory.buffer, p, bytes.length).set(bytes);
  const r = fn(p, bytes.length);
  ex.sw_dealloc(p, bytes.length);
  const mem = new Uint8Array(memory.buffer);
  let end = r;
  while (mem[end] !== 0) end++;
  const s = dec.decode(mem.subarray(r, end));
  ex.sw_free(r);
  return s;
}
const req = JSON.stringify({ schema: 'procgen-request.v1', generator, seed, params: {} });
const result = call(ex.sw_generate, req);
const sha = createHash('sha256').update(result).digest('hex');
const viaWasm = call(ex.sw_hash, result);
if (viaWasm !== sha) throw new Error(`sw_hash ${viaWasm} != node sha256 ${sha}`);
if (call(ex.sw_hash, '{"a":1.5}') !== '') throw new Error('sw_hash must return "" for non-integers');
console.log(`${generator} ${seed} ${sha} ${JSON.parse(result).status}`);

if (golden) {
  const text = await readFile(new URL('../../spec/fixtures/golden.jsonl', import.meta.url), 'utf8');
  const canon = (v) => Array.isArray(v) ? `[${v.map(canon).join(',')}]`
    : v !== null && typeof v === 'object' ? `{${Object.keys(v).sort().map((k) => `${JSON.stringify(k)}:${canon(v[k])}`).join(',')}}`
    : JSON.stringify(v);
  let pass = 0, total = 0;
  const NL = String.fromCharCode(10), CR = String.fromCharCode(13);
  for (const line of text.split(NL).map((l) => (l.endsWith(CR) ? l.slice(0, -1) : l)).filter(Boolean)) {
    const c = JSON.parse(line);
    total++;
    const h = createHash('sha256').update(call(ex.sw_generate, canon(c.request))).digest('hex');
    if (h === c.hash) pass++; else console.log(`FAIL ${c.id}`);
  }
  console.log(`golden (wasm): ${pass}/${total} passed`);
  if (pass !== total) process.exitCode = 1;
}
