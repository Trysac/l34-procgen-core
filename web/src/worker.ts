// Runs the WebAssembly core off the main thread. A request from a shared URL can be heavy;
// the page stays responsive and kills this worker after a timeout (security review SR-3).
import { loadEngine } from "./engine";
import wasmUrl from "./wasm/seedworks.wasm?url";

interface Job { id: number; op: "generate" | "hash"; text: string }

const ready = loadEngine(fetch(wasmUrl));

self.onmessage = async (e: MessageEvent<Job>) => {
  const { id, op, text } = e.data;
  try {
    const engine = await ready;
    const t0 = performance.now();
    const out = op === "generate" ? engine.generate(text) : engine.hash(text);
    self.postMessage({ id, ok: true, text: out, ms: performance.now() - t0 });
  } catch (err) {
    // After a trap the module state is unknown: report and let the page start a new worker.
    self.postMessage({ id, ok: false, error: String(err) });
    self.close();
  }
};
