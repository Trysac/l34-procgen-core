// Canvas renderer for procgen-result.v1. The core only returns data; this is the "grey grid"
// view the README talks about — engines (and the paid kits) put real art on top.
import { decodeLayer, type OkResult } from "./result";

type RGB = [number, number, number];

const hex = (h: string): RGB => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)];

export interface Theme { dark: boolean }

const P = {
  wall: (t: Theme) => hex(t.dark ? "#15171c" : "#2b2f38"),
  floor: (t: Theme) => hex(t.dark ? "#d9d4c5" : "#f3efe3"),
  biomes: ["#1d4e89", "#3f7cbf", "#e3cf8f", "#7fb069", "#3d7a3a", "#8d8478"].map(hex),
  td: [hex("#30463a"), hex("#e2c98f"), hex("#6f8f6c")],
  rooms: ["#e9c46a", "#f4a261", "#e76f51", "#2a9d8f", "#8ab17d", "#b5838d", "#6d6875", "#90be6d", "#f9c74f", "#577590", "#43aa8b"].map(hex),
  sockets: ["#5f8f4e", "#d9c08a", "#6aa6d8", "#c96f53", "#9a7fc4", "#e8e4d8"].map(hex),
};

const ROOM_TYPES = ["living", "kitchen", "dining", "bedroom", "bath", "storage", "workshop", "office", "common", "guard", "lookout"];

export interface RenderOptions {
  theme: Theme;
  floor?: number; // building.floorplan: which floor to draw
  tileset?: { name: string; sockets: number[] }[]; // wfc.tiled: sockets per tile
  maxPx?: number;
}

/** Draws a result into the canvas and returns the cell size in pixels. */
export function render(canvas: HTMLCanvasElement, r: OkResult, opt: RenderOptions): number {
  const ctx = canvas.getContext("2d");
  if (!ctx) throw new Error("2D canvas not available");
  if (!r.grid) {
    canvas.width = 320; canvas.height = 120;
    ctx.fillStyle = opt.theme.dark ? "#1c1f26" : "#eceae4";
    ctx.fillRect(0, 0, canvas.width, canvas.height);
    ctx.fillStyle = opt.theme.dark ? "#e8e4d8" : "#2b2f38";
    ctx.font = "16px system-ui, sans-serif";
    ctx.fillText("contradiction — no grid for this seed", 16, 64);
    return 0;
  }
  const { w, h } = r.grid;
  const maxPx = opt.maxPx ?? 768;
  const cell = Math.max(1, Math.floor(Math.min(maxPx / w, maxPx / h)));
  canvas.width = w * cell;
  canvas.height = h * cell;
  const g = r.generator;
  if (g === "wfc.tiled" && opt.tileset && cell >= 4) {
    drawWfc(ctx, r, cell, opt);
  } else if (g === "building.floorplan") {
    drawBuilding(ctx, r, cell, opt);
  } else {
    drawTiles(ctx, r, cell, opt.theme);
  }
  if (g === "dungeon.graph" || g === "dungeon.bsp") drawGraph(ctx, r, cell, opt.theme);
  drawMarkers(ctx, r, cell);
  return cell;
}

function colorFor(g: string, v: number, t: Theme, height?: number): RGB {
  if (g.startsWith("maze.") || g === "cave.cellular" || g.startsWith("dungeon.")) return v ? P.floor(t) : P.wall(t);
  if (g === "path.td_route") return P.td[v] ?? P.wall(t);
  if (g === "terrain.fbm") {
    const base = P.biomes[Math.min(v, P.biomes.length - 1)]!;
    if (height === undefined) return base;
    const k = 0.72 + (0.28 * height) / 65535;
    return [base[0] * k, base[1] * k, base[2] * k];
  }
  const s = P.sockets[v % P.sockets.length]!;
  return s;
}

function drawTiles(ctx: CanvasRenderingContext2D, r: OkResult, cell: number, t: Theme) {
  const { w, h, layers } = r.grid!;
  const n = w * h;
  const tiles = decodeLayer(layers.tiles!, n);
  const heights = layers.height ? decodeLayer(layers.height, n) : undefined;
  const img = ctx.createImageData(w * cell, h * cell);
  const d = img.data;
  const W = w * cell;
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const i = y * w + x;
      const c = colorFor(r.generator, tiles[i]!, t, heights?.[i]);
      for (let py = 0; py < cell; py++) {
        let o = ((y * cell + py) * W + x * cell) * 4;
        for (let px = 0; px < cell; px++) {
          d[o] = c[0]; d[o + 1] = c[1]; d[o + 2] = c[2]; d[o + 3] = 255; o += 4;
        }
      }
    }
  }
  ctx.putImageData(img, 0, 0);
}

function drawWfc(ctx: CanvasRenderingContext2D, r: OkResult, cell: number, opt: RenderOptions) {
  const { w, h, layers } = r.grid!;
  const tiles = decodeLayer(layers.tiles!, w * h);
  const ts = opt.tileset!;
  const triangles = (r.params.tileset as unknown) === "dungeon" || typeof r.params.tileset === "object";
  const rgb = (c: RGB) => `rgb(${c[0]},${c[1]},${c[2]})`;
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const s = ts[tiles[y * w + x]!]?.sockets ?? [0, 0, 0, 0];
      const x0 = x * cell, y0 = y * cell, cx = x0 + cell / 2, cy = y0 + cell / 2;
      ctx.fillStyle = rgb(P.sockets[0]!);
      if (triangles) {
        const corners: [number, number][] = [[x0, y0], [x0 + cell, y0], [x0 + cell, y0 + cell], [x0, y0 + cell]];
        for (let d = 0; d < 4; d++) {
          ctx.fillStyle = rgb(P.sockets[s[d]! % P.sockets.length]!);
          ctx.beginPath();
          ctx.moveTo(cx, cy);
          ctx.lineTo(...corners[d]!);
          ctx.lineTo(...corners[(d + 1) % 4]!);
          ctx.closePath();
          ctx.fill();
        }
        continue;
      }
      ctx.fillRect(x0, y0, cell, cell);
      const any = s.some((v) => v > 0);
      for (let d = 0; d < 4; d++) {
        const v = s[d]!;
        if (!v) continue;
        const bw = v === 1 ? cell * 0.42 : cell * 0.22;
        ctx.fillStyle = rgb(P.sockets[v % P.sockets.length]!);
        if (d === 0) ctx.fillRect(cx - bw / 2, y0, bw, cell / 2 + bw / 2);
        if (d === 2) ctx.fillRect(cx - bw / 2, cy - bw / 2, bw, cell / 2 + bw / 2);
        if (d === 1) ctx.fillRect(cx - bw / 2, cy - bw / 2, cell / 2 + bw / 2, bw);
        if (d === 3) ctx.fillRect(x0, cy - bw / 2, cell / 2 + bw / 2, bw);
      }
      if (!any && cell >= 8 && (x * 7 + y * 13) % 5 === 0) {
        ctx.fillStyle = "rgba(255,255,255,0.12)";
        ctx.fillRect(x0 + cell * 0.3, y0 + cell * 0.6, cell * 0.12, cell * 0.12);
      }
    }
  }
}

function drawBuilding(ctx: CanvasRenderingContext2D, r: OkResult, cell: number, opt: RenderOptions) {
  const { w, h, layers } = r.grid!;
  const floor = Math.min(opt.floor ?? 0, Math.max(0, Object.keys(layers).length - 1));
  const layer = floor === 0 ? layers.tiles! : layers[`floor${floor}`]!;
  const labels = decodeLayer(layer, w * h);
  const typeOf = new Map<number, string>();
  for (const n of r.graph.nodes) if (n.id < 100) typeOf.set(n.id, n.tags[0] ?? "");
  const t = opt.theme;
  for (let y = 0; y < h; y++) {
    for (let x = 0; x < w; x++) {
      const v = labels[y * w + x]!;
      let c: RGB;
      if (v === 0) c = t.dark ? [70, 74, 84] : [214, 210, 200];
      else if (v === 255) c = t.dark ? [120, 98, 70] : [176, 148, 108];
      else c = P.rooms[Math.max(0, ROOM_TYPES.indexOf(typeOf.get(v) ?? "")) % P.rooms.length]!;
      ctx.fillStyle = `rgb(${c[0]},${c[1]},${c[2]})`;
      ctx.fillRect(x * cell, y * cell, cell, cell);
      if (v === 255) {
        ctx.strokeStyle = "rgba(0,0,0,0.45)";
        ctx.lineWidth = 1;
        for (let k = 1; k < 4; k++) {
          ctx.beginPath();
          ctx.moveTo(x * cell + (k * cell) / 4, y * cell + 2);
          ctx.lineTo(x * cell + (k * cell) / 4, y * cell + cell - 2);
          ctx.stroke();
        }
      }
    }
  }
  const lw = Math.max(2, cell / 8);
  for (const p of r.placements) {
    if (p.floor !== floor) continue;
    if (p.module !== "wall" && p.module !== "wall_window" && p.module !== "door") continue;
    const x0 = p.x * cell, y0 = p.y * cell;
    const seg: [number, number, number, number] = p.rot === 0 ? [x0, y0, x0 + cell, y0]
      : p.rot === 1 ? [x0 + cell, y0, x0 + cell, y0 + cell]
      : p.rot === 2 ? [x0, y0 + cell, x0 + cell, y0 + cell]
      : [x0, y0, x0, y0 + cell];
    ctx.lineWidth = lw;
    ctx.strokeStyle = p.module === "wall" ? (t.dark ? "#0d0f13" : "#22252c") : p.module === "wall_window" ? "#4f9ee0" : "#9c6b3c";
    ctx.beginPath();
    if (p.module === "door") {
      // a gap with jambs
      const [a, b, c, d] = seg;
      const mx = (a + c) / 2, my = (b + d) / 2, hx = (c - a) * 0.3, hy = (d - b) * 0.3;
      ctx.moveTo(a, b); ctx.lineTo(mx - hx, my - hy);
      ctx.moveTo(mx + hx, my + hy); ctx.lineTo(c, d);
    } else {
      ctx.moveTo(seg[0], seg[1]); ctx.lineTo(seg[2], seg[3]);
    }
    ctx.stroke();
  }
}

function drawGraph(ctx: CanvasRenderingContext2D, r: OkResult, cell: number, t: Theme) {
  if (cell < 3) return;
  const nodes = new Map(r.graph.nodes.map((n) => [n.id, n]));
  const centre = (id: number): [number, number] => {
    const n = nodes.get(id)!;
    return [(n.x + Math.floor(n.w / 2) + 0.5) * cell, (n.y + Math.floor(n.h / 2) + 0.5) * cell];
  };
  ctx.lineWidth = Math.max(1.5, cell / 4);
  for (const e of r.graph.edges) {
    const [ax, ay] = centre(e.a), [bx, by] = centre(e.b);
    ctx.setLineDash(e.kind === "loop" ? [cell, cell * 0.7] : []);
    ctx.strokeStyle = e.locked ? "rgba(214,40,40,0.85)" : e.kind === "loop" ? "rgba(79,134,198,0.85)" : t.dark ? "rgba(233,196,106,0.8)" : "rgba(160,110,20,0.8)";
    ctx.beginPath(); ctx.moveTo(ax, ay); ctx.lineTo(bx, by); ctx.stroke();
  }
  ctx.setLineDash([]);
}

const MARKER: Record<string, [string, string]> = {
  start: ["#2a9d8f", "S"], goal: ["#d1495b", "G"], spawn: ["#d1495b", "◆"], boss: ["#9b2226", "B"],
  key: ["#e9c46a", "K"], treasure: ["#f4a261", "T"], entrance: ["#2a9d8f", "E"],
};

function drawMarkers(ctx: CanvasRenderingContext2D, r: OkResult, cell: number) {
  const size = Math.max(6, Math.min(22, cell * 1.6));
  for (const m of r.markers) {
    const [color, letter] = MARKER[m.kind] ?? ["#ffffff", "?"];
    const cx = (m.x + 0.5) * cell, cy = (m.y + 0.5) * cell;
    ctx.fillStyle = color;
    ctx.strokeStyle = "rgba(0,0,0,0.6)";
    ctx.lineWidth = 1.5;
    ctx.beginPath(); ctx.arc(cx, cy, size / 2, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
    if (size >= 12) {
      ctx.fillStyle = "#101114";
      ctx.font = `600 ${Math.round(size * 0.62)}px system-ui, sans-serif`;
      ctx.textAlign = "center"; ctx.textBaseline = "middle";
      ctx.fillText(letter, cx, cy + 0.5);
    }
  }
}
