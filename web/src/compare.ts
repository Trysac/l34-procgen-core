import { loadEngine } from "./engine";
import bench from "./generated/bench-latest.json";
import wasmUrl from "./wasm/seedworks.wasm?url";

interface Row { impl: string; generator: string; w: number; h: number; ns_per_cell_median: number; ns_per_cell_p95: number; ms_median: number }
interface Bench {
  date?: string;
  machine?: string;
  rows: Row[];
  conformance?: Record<string, string>;
  size?: Record<string, string>;
  factory?: Record<string, string>;
}
const b = bench as unknown as Bench;

try {
  const t = localStorage.getItem("sw-theme");
  if (t && t !== "system") document.documentElement.dataset.theme = t;
} catch { /* private mode */ }

const el = (id: string) => document.getElementById(id)!;

function kv(target: HTMLElement, rec: Record<string, string> | undefined, empty: string) {
  if (!rec || !Object.keys(rec).length) { target.textContent = empty; return; }
  const dl = document.createElement("dl");
  for (const [k, v] of Object.entries(rec)) {
    const dt = document.createElement("dt"); dt.textContent = k;
    const dd = document.createElement("dd"); dd.textContent = v;
    dl.append(dt, dd);
  }
  target.replaceChildren(dl);
}

kv(el("conformance"), b.conformance, "Run `make eval` to record conformance.");
kv(el("size"), { ...(b.size ?? {}), ...(b.factory ?? {}) }, "Run `make bench` to record sizes.");

const impls = ["csharp", "cpp", "wasm-node", "wasm-browser"];
const live: Row[] = [];

function table() {
  const rows = [...b.rows, ...live];
  const gens = [...new Set(rows.map((r) => r.generator))];
  const t = el("perf") as HTMLTableElement;
  t.replaceChildren();
  const head = t.createTHead().insertRow();
  for (const h of ["generator (size)", ...impls]) {
    const th = document.createElement("th"); th.scope = "col"; th.textContent = h; head.append(th);
  }
  const body = t.createTBody();
  for (const g of gens) {
    const tr = body.insertRow();
    const first = rows.find((r) => r.generator === g)!;
    const th = document.createElement("th"); th.scope = "row"; th.textContent = `${g} (${first.w}×${first.h})`;
    th.style.textAlign = "left";
    tr.append(th);
    const vals = impls.map((i) => rows.find((r) => r.generator === g && r.impl === i)?.ns_per_cell_median);
    const best = Math.min(...vals.filter((v): v is number => v !== undefined));
    for (const v of vals) {
      const td = tr.insertCell();
      td.textContent = v === undefined ? "—" : v.toFixed(1);
      if (v !== undefined && v === best) td.className = "ok";
    }
  }
  el("perf-note").textContent = b.date ? `Recorded ${b.date} on ${b.machine ?? "the build machine"}; lower is better, best per row in bold green.` : "No recorded results yet.";
}
table();

el("run").addEventListener("click", async () => {
  const status = el("run-status");
  status.textContent = "loading…";
  const engine = await loadEngine(fetch(wasmUrl));
  const gens = [...new Set(b.rows.map((r) => r.generator))];
  live.length = 0;
  for (const g of gens) {
    const ref = b.rows.find((r) => r.generator === g)!;
    status.textContent = `measuring ${g}…`;
    await new Promise((r) => setTimeout(r, 0));
    const times: number[] = [];
    const iterations = ref.w * ref.h > 100000 ? 3 : 9;
    for (let i = 0; i < iterations; i++) {
      const req = JSON.stringify({ schema: "procgen-request.v1", generator: g, seed: String(i), params: benchParams(g, ref.w) });
      engine.generate(req);
      times.push((engine.lastMs * 1e6) / (ref.w * ref.h));
    }
    times.sort((x, y) => x - y);
    live.push({ impl: "wasm-browser", generator: g, w: ref.w, h: ref.h, ns_per_cell_median: times[Math.floor(times.length / 2)]!, ns_per_cell_p95: times[times.length - 1]!, ms_median: 0 });
    table();
  }
  status.textContent = "done (includes JSON serialisation, like the CLIs)";
});

/** Same parameters as `pgk bench` (both CLIs). */
function benchParams(g: string, s: number): Record<string, unknown> {
  const p: Record<string, unknown> = { w: s, h: s };
  if (g === "path.td_route") Object.assign(p, { min_len: 2, max_len: Math.floor((s * s) / 2) });
  if (g === "dungeon.graph") p.rooms = 24;
  if (g === "building.floorplan") p.floors = 4;
  return p;
}
