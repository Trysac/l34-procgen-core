#!/usr/bin/env node
// Validates the data of spec/ against spec/schemas (JSON Schema 2020-12, Ajv from web/node_modules):
// golden requests, presets, building programs and the 26 full results; plus fresh results of
// every status produced by the C# CLI when it is built.
import { createRequire } from "node:module";
import { readFileSync, readdirSync, existsSync, mkdtempSync, writeFileSync, rmSync } from "node:fs";
import { join, dirname } from "node:path";
import { fileURLToPath } from "node:url";
import { tmpdir } from "node:os";
import { spawnSync } from "node:child_process";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");
const require = createRequire(join(root, "web", "package.json"));
const Ajv2020 = require("ajv/dist/2020").default;
const ajv = new Ajv2020({ allErrors: true, strict: false });
const read = (p) => JSON.parse(readFileSync(join(root, p), "utf8"));
const req = ajv.compile(read("spec/schemas/procgen-request.v1.json"));
const res = ajv.compile(read("spec/schemas/procgen-result.v1.json"));
let n = 0, bad = 0;
const check = (validate, value, label) => {
  n++;
  if (!validate(value)) { bad++; console.error(`INVALID ${label}: ${ajv.errorsText(validate.errors).slice(0, 300)}`); }
};
for (const line of readFileSync(join(root, "spec/fixtures/golden.jsonl"), "utf8").split("\n").filter(Boolean)) {
  const c = JSON.parse(line);
  check(req, c.request, c.id);
}
for (const p of read("spec/presets/presets.json")) check(req, p.request, `preset ${p.name}`);
for (const f of readdirSync(join(root, "spec/fixtures/buildings"))) {
  const b = read(`spec/fixtures/buildings/${f}`);
  const { name, ...params } = b;
  check(req, { schema: "procgen-request.v1", generator: "building.floorplan", seed: "1", params }, `building ${name}`);
}
for (const f of readdirSync(join(root, "spec/fixtures/full"))) check(res, read(`spec/fixtures/full/${f}`), `full/${f}`);
const pgk = join(root, "csharp/src/Seedworks.Cli/bin/Release/net10.0", process.platform === "win32" ? "pgk.exe" : "pgk");
if (existsSync(pgk)) {
  const tmp = mkdtempSync(join(tmpdir(), "sw-"));
  const samples = [
    '{"schema":"procgen-request.v1","generator":"wfc.tiled","seed":"1","params":{"w":12,"h":12,"tileset":{"tiles":[{"name":"a","weight":1,"sockets":[1,2,3,4]}]}}}',
    '{"schema":"procgen-request.v1","generator":"maze.prim","seed":"01","params":{"w":4}}',
    "{not json",
  ];
  samples.forEach((s, i) => {
    const f = join(tmp, `r${i}.json`);
    writeFileSync(f, s);
    const out = spawnSync(pgk, ["gen", f], { encoding: "utf8", env: { ...process.env, DOTNET_ROOT: join(root, ".tools", "dotnet") } });
    check(res, JSON.parse(out.stdout), `pgk sample ${i}`);
  });
  rmSync(tmp, { recursive: true, force: true });
}
console.log(`schemas: ${n - bad}/${n} documents valid`);
process.exit(bad ? 1 : 0);
