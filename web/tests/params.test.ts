import { describe, expect, it } from "vitest";
import { buildRequest, canonical, paramSpecs, parseValue, queryToState, stateToQuery, generatorIds } from "../src/params";
import { decodeLayer } from "../src/result";
import data from "../src/generated/spec-data.json";

const schema = (data as unknown as { requestSchema: Parameters<typeof paramSpecs>[0] }).requestSchema;

describe("params from the request schema", () => {
  it("lists the 13 generators", () => {
    expect(generatorIds(schema)).toHaveLength(13);
  });
  it("knows maze sizes are odd integers 5..1025", () => {
    const w = paramSpecs(schema, "maze.wilson").find((p) => p.name === "w")!;
    expect(w).toMatchObject({ kind: "int", min: 5, max: 1025, odd: true });
  });
  it("offers built-in tilesets plus custom JSON", () => {
    const t = paramSpecs(schema, "wfc.tiled").find((p) => p.name === "tileset")!;
    expect(t.options).toEqual(["paths", "pipes", "dungeon", "custom (JSON)"]);
  });
  it("treats bands and rooms as JSON", () => {
    expect(paramSpecs(schema, "terrain.fbm").find((p) => p.name === "bands")!.kind).toBe("json");
    expect(paramSpecs(schema, "building.floorplan").find((p) => p.name === "rooms")!.kind).toBe("json");
  });
});

describe("URL state", () => {
  it("round-trips scalars and JSON values", () => {
    const s = { generator: "maze.growing_tree", seed: "18446744073709551615", params: { w: 31, mix: { newest: 50, random: 50 } }, compareSeed: "7" };
    const q = stateToQuery(s);
    expect(q).toContain("g=maze.growing_tree");
    expect(queryToState(q, s)).toEqual(s);
  });
  it("keeps the ficha's short form ?g=maze.wilson&seed=42&w=31&h=31", () => {
    expect(queryToState("?g=maze.wilson&seed=42&w=31&h=31", { generator: "x", seed: "0", params: {} })).toEqual({ generator: "maze.wilson", seed: "42", params: { w: 31, h: 31 }, compareSeed: undefined });
  });
  it("parses values like pgk --param", () => {
    expect(parseValue("31")).toBe(31);
    expect(parseValue("L")).toBe("L");
    expect(parseValue("[1,2]")).toEqual([1, 2]);
  });
  it("builds requests and canonical JSON", () => {
    const r = buildRequest({ generator: "maze.prim", seed: "1", params: { h: 5, w: 7 } });
    expect(canonical(JSON.parse(r))).toBe('{"generator":"maze.prim","params":{"h":5,"w":7},"schema":"procgen-request.v1","seed":"1"}');
  });
});

describe("layer decoding", () => {
  it("decodes u8 and u16 RLE", () => {
    // 3 x 7, then 2 x 9  -> bytes 03 07 02 09
    expect([...decodeLayer({ encoding: "u8-rle-base64", data: btoa("\x03\x07\x02\x09") }, 5)]).toEqual([7, 7, 7, 9, 9]);
    // 2 x 0x0102 -> 02 02 01
    expect([...decodeLayer({ encoding: "u16le-rle-base64", data: btoa("\x02\x02\x01") }, 2)]).toEqual([258, 258]);
    expect(() => decodeLayer({ encoding: "u8-rle-base64", data: btoa("\x01\x01") }, 3)).toThrow();
  });
});
