// Types and decoding helpers for procgen-result.v1 (the generated schema types live in
// src/generated/; these are the hand-written views the renderer needs).

export interface Layer { encoding: "u8-rle-base64" | "u16le-rle-base64"; data: string }
export interface Grid { w: number; h: number; legend: Record<string, string>; layers: Record<string, Layer> }
export interface GraphNode { id: number; x: number; y: number; w: number; h: number; floor: number; tags: string[] }
export interface GraphEdge { a: number; b: number; kind: string; locked?: boolean }
export interface Placement { module: string; x: number; y: number; floor: number; rot: number }
export interface Marker { kind: string; x: number; y: number }

export interface OkResult {
  schema: "procgen-result.v1";
  spec_version: string;
  generator: string;
  seed: string;
  status: "ok" | "contradiction";
  params: Record<string, unknown>;
  grid: Grid | null;
  graph: { nodes: GraphNode[]; edges: GraphEdge[] };
  placements: Placement[];
  markers: Marker[];
  stats: Record<string, number>;
}

export interface InvalidResult {
  schema: "procgen-result.v1";
  spec_version: string;
  generator: string | null;
  seed: string | null;
  status: "invalid_params";
  errors: { param: string; code: string }[];
}

export type Result = OkResult | InvalidResult;

function b64(data: string): Uint8Array {
  const bin = atob(data);
  const out = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
  return out;
}

/** Decodes a layer to one value per cell (spec §3.2). */
export function decodeLayer(layer: Layer, cells: number): Uint16Array {
  const bytes = b64(layer.data);
  const out = new Uint16Array(cells);
  let k = 0;
  if (layer.encoding === "u8-rle-base64") {
    for (let i = 0; i + 1 < bytes.length; i += 2) {
      for (let c = 0; c < bytes[i]! && k < cells; c++) out[k++] = bytes[i + 1]!;
    }
  } else {
    for (let i = 0; i + 2 < bytes.length; i += 3) {
      const v = bytes[i + 1]! | (bytes[i + 2]! << 8);
      for (let c = 0; c < bytes[i]! && k < cells; c++) out[k++] = v;
    }
  }
  if (k !== cells) throw new Error(`layer decodes to ${k} cells, expected ${cells}`);
  return out;
}
