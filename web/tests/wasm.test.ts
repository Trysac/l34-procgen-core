import { describe, expect, it } from "vitest";
import { existsSync, readFileSync } from "node:fs";
import { createHash } from "node:crypto";
import { join } from "node:path";
import { loadEngine } from "../src/engine";

const wasmPath = join(__dirname, "..", "src", "wasm", "seedworks.wasm");
const goldenPath = join(__dirname, "..", "..", "spec", "fixtures", "golden.jsonl");

function canonical(v: unknown): string {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    const o = v as Record<string, unknown>;
    return "{" + Object.keys(o).sort().map((k) => JSON.stringify(k) + ":" + canonical(o[k])).join(",") + "}";
  }
  return JSON.stringify(v);
}

describe.skipIf(!existsSync(wasmPath))("WebAssembly core", () => {
  it("matches the small and medium golden cases", async () => {
    const engine = await loadEngine(readFileSync(wasmPath));
    const cases = readFileSync(goldenPath, "utf8").split("\n").filter(Boolean).map((l) => JSON.parse(l) as { id: string; request: unknown; hash: string })
      .filter((c) => /\/(small|medium)\//.test(c.id));
    expect(cases.length).toBe(130);
    for (const c of cases) {
      const out = engine.generate(canonical(c.request));
      expect(createHash("sha256").update(out).digest("hex"), c.id).toBe(c.hash);
      expect(engine.hash(out)).toBe(c.hash);
    }
  });
  it("never throws on hostile input", async () => {
    const engine = await loadEngine(readFileSync(wasmPath));
    for (const bad of ["", "{", "[]", '{"a":' + "[".repeat(40), "\u0000", '{"schema":"procgen-request.v1","generator":"maze.prim","seed":"1","params":{"w":"x"}}']) {
      const r = JSON.parse(engine.generate(bad)) as { status: string };
      expect(r.status).toBe("invalid_params");
    }
    expect(engine.hash("not json")).toBe("");
  });
});
