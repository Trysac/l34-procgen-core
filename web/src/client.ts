// Promise-based client of src/worker.ts with a hard timeout: a runaway request terminates the
// worker (and frees its WebAssembly memory) instead of freezing the tab.

interface Reply { id: number; ok: boolean; text?: string; ms?: number; error?: string }
interface Pending { resolve: (r: { text: string; ms: number }) => void; reject: (e: Error) => void; timer: ReturnType<typeof setTimeout> }

export class EngineClient {
  private worker?: Worker;
  private seq = 0;
  private readonly pending = new Map<number, Pending>();

  constructor(private readonly timeoutMs = 10_000) {}

  private spawn(): Worker {
    const w = new Worker(new URL("./worker.ts", import.meta.url), { type: "module" });
    w.onmessage = (e: MessageEvent<Reply>) => {
      const p = this.pending.get(e.data.id);
      if (!p) return;
      clearTimeout(p.timer);
      this.pending.delete(e.data.id);
      if (e.data.ok) p.resolve({ text: e.data.text ?? "", ms: e.data.ms ?? 0 });
      else { this.reset(); p.reject(new Error(e.data.error ?? "engine error")); }
    };
    w.onerror = (e) => { e.preventDefault(); this.fail(new Error(e.message || "worker error")); };
    return w;
  }

  private reset() {
    this.worker?.terminate();
    this.worker = undefined;
  }

  private fail(err: Error) {
    this.reset();
    for (const [, p] of this.pending) { clearTimeout(p.timer); p.reject(err); }
    this.pending.clear();
  }

  call(op: "generate" | "hash", text: string): Promise<{ text: string; ms: number }> {
    this.worker ??= this.spawn();
    const id = ++this.seq;
    const worker = this.worker;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => this.fail(new Error(`timed out after ${this.timeoutMs / 1000} s`)), this.timeoutMs);
      this.pending.set(id, { resolve, reject, timer });
      worker.postMessage({ id, op, text });
    });
  }
}
