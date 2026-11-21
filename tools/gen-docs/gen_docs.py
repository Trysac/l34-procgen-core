#!/usr/bin/env python3
"""Generates docs/generators/<id>.md (one article per generator) and docs/img/<id>.png.

Parameters come from spec/schemas (source of truth), pictures from `pgk render`, costs from
bench/results/latest.json when present. Usage:
  python -I tools/gen-docs/gen_docs.py --pgk <path-to-pgk>
"""
from __future__ import annotations

import argparse
import json
import pathlib
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]

INFO = {
    "maze.backtracker": ("Recursive backtracker", "Depth-first carving with an explicit stack: long, winding corridors and few dead ends.", "§4", "Spanning tree at braid 0: passages = cells − 1, one connected region.", "w, h odd; braid: chance (%) of opening each dead end.", {"w": 31, "h": 21}),
    "maze.prim": ("Randomised Prim", "Grows the maze from a random frontier cell: many short dead ends, a 'bushy' look.", "§4", "Spanning tree at braid 0.", "w, h odd; braid.", {"w": 31, "h": 21}),
    "maze.kruskal": ("Randomised Kruskal", "Shuffles every wall and removes it when it joins two different sets (union-find).", "§4", "Spanning tree at braid 0.", "w, h odd; braid.", {"w": 31, "h": 21}),
    "maze.wilson": ("Wilson (loop-erased random walks)", "Samples uniformly among all spanning trees (verified with a χ² test on 3×3).", "§4", "Spanning tree at braid 0; uniform distribution.", "w, h odd; braid.", {"w": 31, "h": 21}),
    "maze.eller": ("Eller", "Row by row with set labels: memory O(w), suitable for endless mazes.", "§4", "Spanning tree at braid 0; memory O(w).", "w, h odd; braid.", {"w": 31, "h": 21}),
    "maze.growing_tree": ("Growing tree", "Generalises backtracker and Prim: `mix` picks the newest, a random or the oldest active cell.", "§4", "Spanning tree at braid 0.", "w, h odd; braid; mix {newest, random, oldest} adding up to 100.", {"w": 31, "h": 21, "mix": {"newest": 50, "random": 50, "oldest": 0}}),
    "cave.cellular": ("Cellular-automaton cave", "Random fill, birth/survive smoothing steps, then only the largest 4-connected region is kept.", "§5", "One connected floor region; solid border.", "fill %, steps, birth, survive, min_region (retries up to 8 times).", {"w": 64, "h": 40}),
    "terrain.fbm": ("Integer fBm terrain", "Value noise in Q16 fixed point with a smoothstep fade, summed over octaves; heights become biomes through thresholds.", "§6", "Heights in [0, 65535]; every cell has a biome.", "octaves 1–8, scale (cell size of octave 0), bands (thresholds).", {"w": 96, "h": 64}),
    "path.td_route": ("Tower-defense route", "Budgeted depth-first search for a route with length and turn limits that never touches itself, plus up to two branches and build slots.", "§7", "Route from every spawn to the goal; length and turns within range; no self-contact in the 4-neighbourhood.", "spawns 1–3, goal side, min_len, max_len, max_turns, buildable_ratio.", {"w": 24, "h": 16, "spawns": 2}),
    "dungeon.bsp": ("BSP dungeon", "Binary space partition into leaves, one room per leaf, siblings joined by L-shaped or straight corridors.", "§8", "All rooms reachable; no overlaps.", "min_room, max_depth, corridor L|straight.", {"w": 64, "h": 40}),
    "dungeon.graph": ("Graph dungeon", "Rooms placed by rejection sampling, exact integer Delaunay, MST plus loops, then start / boss / key / treasure tags.", "§9", "Graph = Delaunay MST + loops; boss at maximum distance from start; key reachable before the boss doors.", "rooms 4–64, sizes, loop_ratio.", {"rooms": 14, "w": 64, "h": 48}),
    "wfc.tiled": ("Simple-tiled WFC", "Wave function collapse over socket rules with a trail-based backtracker; contradictions are reported, never hidden.", "§10", "Every neighbour pair satisfies the socket rules, or status `contradiction`.", "tileset (paths, pipes, dungeon or inline), max_backtracks.", {"w": 24, "h": 16, "tileset": "pipes"}),
    "building.floorplan": ("Building floorplan", "A hall spine from the entrance, rooms packed along it per floor, stairs aligned across floors; returns module placements.", "§11", "Every room reachable from the entrance; stairs aligned; windows only on exterior walls.", "w, h (2 m modules), floors 1–4, entrance_side, rooms [{type, min_area}].", {"w": 12, "h": 8, "floors": 2}),
}


def schema_params(gen: str) -> dict:
    s = json.loads((ROOT / "spec" / "schemas" / "procgen-request.v1.json").read_text(encoding="utf-8"))
    for rule in s["allOf"]:
        if rule["if"]["properties"]["generator"]["const"] == gen:
            return rule["then"]["properties"]["params"]["properties"]
    return {}


def describe(p: dict) -> str:
    if p.get("type") == "integer":
        extra = ", odd" if p.get("not") else ""
        return f"integer {p['minimum']}–{p['maximum']}{extra}"
    if "enum" in p:
        return " \\| ".join(f"`{e}`" for e in p["enum"])
    if "oneOf" in p:
        return "built-in name or inline `{tiles:[…]}`"
    if p.get("type") == "array":
        return f"array ({p.get('minItems', 0)}–{p.get('maxItems', '∞')} items)"
    if p.get("type") == "object":
        return "object"
    return "see spec"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--pgk", required=True)
    args = ap.parse_args()
    pgk = str(pathlib.Path(args.pgk).resolve())
    out = ROOT / "docs" / "generators"
    img = ROOT / "docs" / "img"
    out.mkdir(parents=True, exist_ok=True)
    img.mkdir(parents=True, exist_ok=True)
    bench = {}
    latest = ROOT / "bench" / "results" / "latest.json"
    if latest.exists():
        for r in json.loads(latest.read_text(encoding="utf-8")).get("rows", []):
            bench.setdefault(r["generator"], {})[r["impl"]] = r
    index = ["# Generators", "", "| Generator | What it makes | Invariant checked |", "|---|---|---|"]
    with tempfile.TemporaryDirectory() as tmp:
        for gen, (title, what, sec, inv, knobs, params) in INFO.items():
            req = {"schema": "procgen-request.v1", "generator": gen, "seed": "7", "params": params}
            rp = pathlib.Path(tmp) / "r.json"
            rp.write_text(json.dumps(req), encoding="utf-8")
            res = pathlib.Path(tmp) / "o.json"
            subprocess.run([pgk, "gen", str(rp), "-o", str(res)], check=False)
            subprocess.run([pgk, "render", str(res), "-o", str(img / f"{gen}.png"), "--scale", "6" if gen != "terrain.fbm" else "4"], check=True, capture_output=True)
            result = json.loads(res.read_text(encoding="utf-8"))
            rows = "\n".join(f"| `{k}` | {describe(v)} |" for k, v in schema_params(gen).items())
            stats = ", ".join(f"`{k}`" for k in result.get("stats", {}))
            cost = bench.get(gen, {})
            cost_lines = "\n".join(
                f"| {impl} | {r['w']}×{r['h']} | {r['ns_per_cell_median']:.1f} | {r['ms_median']:.2f} |" for impl, r in sorted(cost.items()))
            cost_md = ("| Implementation | Size | ns/cell (median) | ms (median) |\n|---|---|---|---|\n" + cost_lines) if cost_lines else "Run `make bench` to fill this table."
            args_cli = " ".join(f"--param {k}={json.dumps(v, separators=(',', ':'))}" for k, v in params.items())
            doc = f"""# `{gen}` — {title}

{what}

![{gen}, seed 7](../img/{gen}.png)

*Seed 7, `pgk render` debug palette. Try it in the playground: `?g={gen}&seed=7`.*

## Invariants (checked by property tests in C# and C++)
{inv}

## Parameters
| Name | Domain |
|---|---|
{rows}

Knobs in one line: {knobs} Defaults and error codes: [`spec/ALGORITHMS.md` {sec}](../../spec/ALGORITHMS.md).

## Algorithm
The normative, draw-by-draw description is [`spec/ALGORITHMS.md` {sec}](../../spec/ALGORITHMS.md). Both
implementations follow it step by step; the C++ one was written from that text alone.

```mermaid
flowchart LR
  req[procgen-request.v1] --> v[validate params §2]
  v -->|errors| inv[invalid_params]
  v --> rng["PCG32 stream<br/>SplitMix64(seed ⊕ FNV1a64('{gen}'))"]
  rng --> alg[{title}]
  alg --> out[procgen-result.v1<br/>grid · graph · markers · stats]
```

## Output
Stats: {stats or 'none'}.

## Cost
{cost_md}

## Try it
```bash
pgk gen --generator {gen} --seed 7 {args_cli}
```
"""
            (out / f"{gen}.md").write_text(doc, encoding="utf-8", newline="\n")
            index.append(f"| [`{gen}`]({gen}.md) | {what} | {inv} |")
    (out / "README.md").write_text("\n".join(index) + "\n", encoding="utf-8", newline="\n")
    print(f"wrote {len(INFO)} generator articles")
    return 0


if __name__ == "__main__":
    sys.exit(main())
