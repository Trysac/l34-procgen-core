import { sha256Hex } from "./engine";
import { EngineClient } from "./client";
import { paramSpecs, generatorIds, queryToState, stateToQuery, buildRequest, randomSeed, canonical, parseValue, type PlaygroundState } from "./params";
import { render } from "./render";
import type { Result, OkResult } from "./result";
import specData from "./generated/spec-data.json";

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
const engine = new EngineClient(10_000);
let busy = false;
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
    if (spec.kind === "int" && spec.min !== undefined && spec.max !== undefined) {
      const hint = document.createElement("span");
      hint.className = "hint";
      hint.textContent = ` ${spec.min}–${spec.max}${spec.odd ? ", odd" : ""}`;
      label.append(hint);
    }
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
async function generate() {
  if (busy) return;
  busy = true;
  const s = readState();
  const request = buildRequest(s);
  setStatus("Generating…");
  try {
    const r1 = await engine.call("generate", request);
    const result = JSON.parse(r1.text) as Result;
    current = { text: r1.text, result, request };
    second = undefined;
    if (s.compareSeed) {
      const r2 = await engine.call("generate", buildRequest({ ...s, seed: s.compareSeed }));
      second = { text: r2.text, result: JSON.parse(r2.text) as Result };
    }
    history.replaceState(null, "", stateToQuery(s));
    floor = 0;
    if (result.status === "invalid_params") {
      setStatus("Some parameters are not valid: " + result.errors.map((e) => `${e.param} (${e.code})`).join(", ") + ". Fix them and generate again.", true);
    } else {
      setStatus(`${result.status} · ${r1.ms.toFixed(1)} ms in WebAssembly · ${(r1.text.length / 1024).toFixed(1)} KB canonical JSON`, result.status !== "ok");
    }
    draw();
    await showHash(false);
    showStats();
  } catch (e) {
    setStatus(`The WebAssembly core stopped (${e instanceof Error ? e.message : String(e)}). Try a smaller request.`, true);
  } finally {
    busy = false;
  }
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
  if (!current) return;
  const rows: [string, string, string?][] = [];
  const moduleHash = (await engine.call("hash", current.text)).text;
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
els.form.addEventListener("submit", (e) => {
  e.preventDefault();
  void generate().then(() => {
    // On a phone the map sits under the form: bring the result into view.
    const stage = document.querySelector(".stage");
    if (stage && matchMedia("(max-width: 860px)").matches && stage.getBoundingClientRect().top > innerHeight * 0.6) stage.scrollIntoView({ block: "start" });
  });
});
// Native validation stops the submit with a generic bubble; say what is wrong in the status line too.
els.form.addEventListener("invalid", (e) => {
  const el = e.target as HTMLInputElement;
  const name = el.id === "seed" || el.id === "seed2" ? "Seed" : (el.dataset.param ?? el.id);
  const rule = el.id === "seed" || el.id === "seed2" ? "a whole number from 0 to 18446744073709551615"
    : el.type === "number" ? `a whole number from ${el.min} to ${el.max}${el.step === "2" ? ", odd" : ""}` : "a valid value";
  setStatus(`${name} must be ${rule}.`, true);
}, true);
els.generator.addEventListener("change", () => { buildParams({}); void generate(); });
els.dice.addEventListener("click", () => { els.seed.value = randomSeed(); void generate(); });
els.compare.addEventListener("change", () => {
  els.seed2.disabled = !els.compare.checked;
  if (els.compare.checked && !els.seed2.value) els.seed2.value = randomSeed();
  void generate();
});
els.preset.addEventListener("change", () => {
  const p = data.presets[Number(els.preset.value)];
  if (!p) return;
  writeState({ generator: p.request.generator, seed: p.request.seed, params: p.request.params });
  void generate();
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
  await generate();
}
void main();
