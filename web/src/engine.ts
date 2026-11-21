// Seedworks engine: the C++ core compiled to WebAssembly (wasm32-wasi, reactor) behind a tiny
// typed wrapper. The module performs no I/O, so the WASI imports are inert stubs.

export interface Engine {
  /** Runs a procgen-request.v1 JSON text and returns the canonical procgen-result.v1 text. */
  generate(requestJson: string): string;
  /** SHA-256 (hex) of the canonical form of a result JSON text, computed inside the module. */
  hash(resultJson: string): string;
  /** Milliseconds spent in the last generate() call. */
  lastMs: number;
}

interface Exports {
  memory: WebAssembly.Memory;
  sw_alloc(n: number): number;
  sw_dealloc(p: number, n: number): void;
  sw_generate(p: number, n: number): number;
  sw_hash(p: number, n: number): number;
  sw_free(p: number): void;
  _initialize?: () => void;
}

const ENOSYS = 52;

/** Inert WASI preview1 imports: every function returns ENOSYS except the few libc needs at start. */
export function wasiStubs(module: WebAssembly.Module): WebAssembly.Imports {
  const imports: WebAssembly.Imports = {};
  let memory: WebAssembly.Memory | undefined;
  const setMemory = (m: WebAssembly.Memory) => { memory = m; };
  for (const imp of WebAssembly.Module.imports(module)) {
    if (imp.kind !== "function") continue;
    const ns = (imports[imp.module] ??= {}) as Record<string, unknown>;
    ns[imp.name] = (...args: number[]): number => {
      switch (imp.name) {
        case "environ_sizes_get":
        case "args_sizes_get": {
          if (memory) {
            const v = new DataView(memory.buffer);
            v.setUint32(args[0]!, 0, true);
            v.setUint32(args[1]!, 0, true);
          }
          return 0;
        }
        case "environ_get":
        case "args_get":
          return 0;
        case "proc_exit":
          throw new Error(`wasm proc_exit(${args[0]})`);
        default:
          return ENOSYS;
      }
    };
  }
  (imports as Record<string, unknown>).__setMemory = setMemory;
  return imports;
}

const encoder = new TextEncoder();
const decoder = new TextDecoder();

export async function loadEngine(source: BufferSource | Response | Promise<Response>): Promise<Engine> {
  const module = source instanceof Response || source instanceof Promise
    ? await WebAssembly.compileStreaming(source)
    : await WebAssembly.compile(source);
  const imports = wasiStubs(module);
  const setMemory = (imports as Record<string, unknown>).__setMemory as (m: WebAssembly.Memory) => void;
  delete (imports as Record<string, unknown>).__setMemory;
  const instance = await WebAssembly.instantiate(module, imports);
  const ex = instance.exports as unknown as Exports;
  setMemory(ex.memory);
  ex._initialize?.();

  const call = (fn: (p: number, n: number) => number, text: string): string => {
    const bytes = encoder.encode(text);
    const p = ex.sw_alloc(bytes.length + 1);
    if (p === 0) throw new Error("WebAssembly core: out of memory");
    let out = 0;
    try {
      new Uint8Array(ex.memory.buffer, p, bytes.length).set(bytes);
      out = fn(p, bytes.length);
    } finally {
      ex.sw_dealloc(p, bytes.length + 1);
    }
    if (out === 0) throw new Error("WebAssembly core returned no result");
    try {
      const mem = new Uint8Array(ex.memory.buffer);
      const end = mem.indexOf(0, out);
      if (end < 0) throw new Error("WebAssembly core returned an unterminated string");
      return decoder.decode(mem.subarray(out, end));
    } finally {
      ex.sw_free(out);
    }
  };

  const engine: Engine = {
    lastMs: 0,
    generate(requestJson) {
      const t0 = performance.now();
      const r = call(ex.sw_generate, requestJson);
      engine.lastMs = performance.now() - t0;
      return r;
    },
    hash(resultJson) {
      return call(ex.sw_hash, resultJson);
    },
  };
  return engine;
}

/** SHA-256 hex with WebCrypto: an independent check of the module's own hash. */
export async function sha256Hex(text: string): Promise<string> {
  const d = await crypto.subtle.digest("SHA-256", encoder.encode(text));
  return [...new Uint8Array(d)].map((b) => b.toString(16).padStart(2, "0")).join("");
}
