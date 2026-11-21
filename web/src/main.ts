import { loadEngine, sha256Hex, type Engine } from "./engine";
import { paramSpecs, generatorIds, queryToState, stateToQuery, buildRequest, randomSeed, canonical, parseValue, type PlaygroundState } from "./params";
import { render } from "./render";
import type { Result, OkResult } from "./result";
import specData from "./generated/spec-data.json";
import wasmUrl from "./wasm/seedworks.wasm?url";

type SpecData = {
  requestSchema: Parameters<typeof paramSpecs>[0];
  presets: { name: string; request: { generator: string; seed: string; params: Record<string, unknown> } }[];
  tilesets: Record<string, { name: string; sockets: number[] }[]>;
  golden: Record<string, string>;
};
const data = specData as unknown as SpecData;

const $ = <T extends HTMLElement>(id: string) => document.getElementById(id) as T;
const els = {
  form: $<HTMLFormElement>("controls"), preset: $<HTMLSelectElement>("preset"), generator: $<HTMLSelectElement>("generator"),
  seed: $<HTMLInputElement>("seed"), dice: $<HTMLButtonElement>("dice"), params: $<HTMLFieldSetElement>("params"),
  compare: $<HTMLInputElement>("compare"), seed2: $<HTMLInputElement>("seed2"), status: $<HTMLParagraphElement>("status"),
  view: $<HTMLCanvasElement>("view"), view2: $<HTMLCanvasElement>("view2"), fig2: $<HTMLElement>("fig2"),
  cap1: $<HTMLElement>("cap1"), cap2: $<HTMLElement>("cap2"), hash: $<HTMLDListElement>("hash"),
  stats: $<HTMLTableElement>("stats"), floors: $<HTMLDivElement>("floors"), floorButtons: $<HTMLDivElement>("floor-buttons"),
  theme: $<HTMLButtonElement>("theme"),
};

const DEFAULT: PlaygroundState = { generator: "maze.wilson", seed: "42", params: { w: 31, h: 31 } };
let engine: Engine | undefined;
let current: { text: string; result: Result; request: string } | undefined;
let second: { text: string; result: Result } | undefined;
let floor = 0;

function setStatus(msg: string, bad = false) {
  els.status.textContent = msg;
  els.status.classList.toggle("bad", bad);
}

// ------------------------------------------------------------------ theme
const THEMES = ["system", "light", "dark"] as const;
let theme: (typeof THEMES)[number] = "system";
try { theme = (localStorage.getItem("sw-theme") as typeof theme) ?? "system"; } catch { /* private mode */ }
function applyTheme() {
  if (theme === "system") delete document.documentElement.dataset.theme;
  else document.documentElement.dataset.theme = theme;
  els.theme.textContent = `Theme: ${theme}`;
  try { localStorage.setItem("sw-theme", theme); } catch { /* ignore */ }
}
const isDark = () => theme === "dark" || (theme === "system" && matchMedia("(prefers-color-scheme: dark)").matches);
els.theme.addEventListener("click", () => {
  theme = THEMES[(THEMES.indexOf(theme) + 1) % THEMES.length]!;
  applyTheme();
  draw();
});
matchMedia("(prefers-color-scheme: dark)").addEventListener("change", () => draw());

// ------------------------------------------------------------------ form
function fillGenerators() {
  const groups = new Map<string, string[]>();
  for (const id of generatorIds(data.requestSchema)) {
    const fam = id.split(".")[0]!;
    groups.set(fam, [...(groups.get(fam) ?? []), id]);
  }
  for (const [fam, ids] of groups) {
    const og = document.createElement("optgroup");
    og.label = fam;
    for (const id of ids) og.append(new Option(id, id));
    els.generator.append(og);
  }
  els.preset.append(new Option("— choose a preset —", ""));
  data.presets.forEach((p, i) => els.preset.append(new Option(`${p.name} (${p.request.generator})`, String(i))));
}

function buildParams(values: Record<string, unknown>) {
  els.params.querySelectorAll(":scope > :not(legend)").forEach((n) => n.remove());
  for (const spec of paramSpecs(data.requestSchema, els.generator.value)) {
    const id = `p-${spec.name}`;
    const label = document.createElement("label");
    label.htmlFor = id;
    label.textContent = spec.name;
    let input: HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement;
    const v = values[spec.name];
    if (spec.kind === "int") {
      const i = document.createElement("input");
      i.type = "number";
      if (spec.min !== undefined) i.min = String(spec.min);
      if (spec.max !== undefined) i.max = String(spec.max);
      i.step = spec.odd ? "2" : "1";
      i.placeholder = "default";
      i.value = typeof v === "number" ? String(v) : "";
      i.title = `${spec.min}–${spec.max}${spec.odd ? ", odd" : ""}`;
      input = i;
    } else if (spec.kind === "enum") {
      const s = document.createElement("select");
      s.append(new Option("default", ""));
      for (const o of spec.options ?? []) s.append(new Option(o, o));
      s.value = typeof v === "string" ? v : v !== undefined ? "custom (JSON)" : "";
      input = s;
    } else {
      const t = document.createElement("textarea");
      t.placeholder = "default (JSON)";
      t.value = v === undefined ? "" : JSON.stringify(v);
      input = t;
      label.classList.add("full");
      t.classList.add("full");
    }
    input.id = id;
    input.dataset.param = spec.name;
    input.dataset.kind = spec.kind;
    if (spec.kind === "enum" && v !== undefined && typeof v !== "string") input.dataset.custom = JSON.stringify(v);
    els.params.append(label, input);
  }
}

function readState(): PlaygroundState {
  const params: Record<string, unknown> = {};
  els.params.querySelectorAll<HTMLInputElement>("[data-param]").forEach((el) => {
    const name = el.dataset.param!;
    if (el.value === "") return;
    if (el.dataset.kind === "int") params[name] = Number(el.value);
    else if (el.value === "custom (JSON)") params[name] = el.dataset.custom ? JSON.parse(el.dataset.custom) : {};
    else if (el.dataset.kind === "json") params[name] = parseValue(el.value);
    else params[name] = el.value;
  });
  return { generator: els.generator.value, seed: els.seed.value.trim(), params, compareSeed: els.compare.checked ? els.seed2.value.trim() : undefined };
}

function writeState(s: PlaygroundState) {
  els.generator.value = s.generator;
  els.seed.value = s.seed;
  buildParams(s.params);
  els.compare.checked = !!s.compareSeed;
  els.seed2.disabled = !s.compareSeed;
  els.seed2.value = s.compareSeed ?? "";
}

// ------------------------------------------------------------------ run
function generate() {
  if (!engine) return;
  const s = readState();
  const request = buildRequest(s);
  const text = engine.generate(request);
  const ms = engine.lastMs;
  const result = JSON.parse(text) as Result;
  current = { text, result, request };
  second = undefined;
  if (s.compareSeed) {
    const t2 = engine.generate(buildRequest({ ...s, seed: s.compareSeed }));
    second = { text: t2, result: JSON.parse(t2) as Result };
  }
  history.replaceState(null, "", stateToQuery(s));
  floor = 0;
  if (result.status === "invalid_params") {
    setStatus("invalid_params: " + result.errors.map((e) => `${e.param} (${e.code})`).join(", "), true);
  } else {
    setStatus(`${result.status} · ${ms.toFixed(1)} ms in WebAssembly · ${(text.length / 1024).toFixed(1)} KB canonical JSON`, result.status !== "ok");
  }
  draw();
  void showHash(false);
  showStats();
}

function tilesetFor(r: OkResult) {
  const t = r.params.tileset;
  if (typeof t === "string") return data.tilesets[t];
  if (t && typeof t === "object") return (t as { tiles: { name: string; sockets: number[] }[] }).tiles;
  return undefined;
}

function draw() {
  if (!current || current.result.status === "invalid_params") return;
  const r = current.result;
  const opt = { theme: { dark: isDark() }, floor, tileset: tilesetFor(r), maxPx: second ? 480 : 720 };
  render(els.view, r, opt);
  els.cap1.textContent = `${r.generator} · seed ${r.seed}`;
  els.fig2.hidden = !second;
  if (second && second.result.status !== "invalid_params") {
    render(els.view2, second.result, { ...opt, tileset: tilesetFor(second.result) });
    els.cap2.textContent = `${second.result.generator} · seed ${second.result.seed}`;
  }
  const floors = r.generator === "building.floorplan" ? Number(r.params.floors ?? 1) : 0;
  els.floors.hidden = floors <= 1;
  els.floorButtons.replaceChildren(...Array.from({ length: floors }, (_, f) => {
    const b = document.createElement("button");
    b.type = "button";
    b.setAttribute("role", "radio");
    b.setAttribute("aria-checked", String(f === floor));
    b.textContent = String(f);
    b.addEventListener("click", () => { floor = f; draw(); });
    return b;
  }));
}

async function showHash(full: boolean) {
  if (!current || !engine) return;
  const rows: [string, string, string?][] = [];
  const moduleHash = engine.hash(current.text);
  rows.push(["SHA-256 (wasm)", moduleHash]);
  if (full) {
    const webcrypto = await sha256Hex(current.text);
    rows.push(["SHA-256 (WebCrypto)", webcrypto, webcrypto === moduleHash ? "ok" : "bad"]);
    const golden = data.golden[canonical(JSON.parse(current.request))];
    if (golden) rows.push(["Golden fixture", golden === moduleHash ? "matches spec/fixtures ✓" : "MISMATCH ✗", golden === moduleHash ? "ok" : "bad"]);
    else rows.push(["Golden fixture", "not one of the 260 cases — compare with `pgk gen` in C# or C++"]);
  }
  rows.push(["Request", canonical(JSON.parse(current.request))]);
  els.hash.replaceChildren(...rows.flatMap(([k, v, cls]) => {
    const dt = document.createElement("dt"); dt.textContent = k;
    const dd = document.createElement("dd"); dd.textContent = v;
    if (cls) dd.className = cls;
    return [dt, dd];
  }));
}

function showStats() {
  const body = els.stats.tBodies[0]!;
  body.replaceChildren();
  if (!current || current.result.status === "invalid_params") return;
  for (const [k, v] of Object.entries(current.result.stats)) {
    const tr = body.insertRow();
    tr.insertCell().textContent = k;
    tr.insertCell().textContent = String(v);
  }
}

function download(name: string, blob: Blob) {
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 1000);
}

// ------------------------------------------------------------------ wiring
els.form.addEventListener("submit", (e) => { e.preventDefault(); generate(); });
els.generator.addEventListener("change", () => { buildParams({}); generate(); });
els.dice.addEventListener("click", () => { els.seed.value = randomSeed(); generate(); });
els.compare.addEventListener("change", () => {
  els.seed2.disabled = !els.compare.checked;
  if (els.compare.checked && !els.seed2.value) els.seed2.value = randomSeed();
  generate();
});
els.preset.addEventListener("change", () => {
  const p = data.presets[Number(els.preset.value)];
  if (!p) return;
  writeState({ generator: p.request.generator, seed: p.request.seed, params: p.request.params });
  generate();
});
$("verify").addEventListener("click", () => void showHash(true));
$("link").addEventListener("click", async () => {
  try {
    await navigator.clipboard.writeText(location.href);
    setStatus("Link copied: the URL carries the whole request.");
  } catch {
    setStatus("Copy failed: copy the address bar instead.", true);
  }
});
$("json").addEventListener("click", () => {
  if (current) download(`${current.result.generator ?? "result"}-${current.result.seed ?? "x"}.json`, new Blob([current.text + "\n"], { type: "application/json" }));
});
$("png").addEventListener("click", () => {
  els.view.toBlob((b) => b && current && download(`${current.result.generator}-${current.result.seed}.png`, b));
});

async function main() {
  applyTheme();
  fillGenerators();
  writeState(queryToState(location.search, DEFAULT));
  setStatus("Loading the WebAssembly core…");
  try {
    engine = await loadEngine(fetch(wasmUrl));
    generate();
  } catch (e) {
    setStatus(`Could not load the WebAssembly core: ${String(e)}`, true);
  }
}
void main();
