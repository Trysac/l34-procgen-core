#!/usr/bin/env python3
"""Builds spec/fixtures/: 260 golden cases (13 generators x 4 sizes x 5 seeds).

The first implementation that passes the property bank *proposes* the hashes (spec R4 §5);
the second one *confirms* them with `pgk check spec/fixtures`. 26 small results are also
stored in full under spec/fixtures/full/ so that a human can read a diff.

Usage: python -I tools/gen-fixtures/gen_fixtures.py --pgk <path-to-pgk> [--check-only]
Standard library only.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import pathlib
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
FIXTURES = ROOT / "spec" / "fixtures"
SEEDS = ["0", "1", "42", "4294967303", "18446744073709551615"]
MAZES = ["maze.backtracker", "maze.prim", "maze.kruskal", "maze.wilson", "maze.eller", "maze.growing_tree"]


def sizes(gen: str) -> list[tuple[str, dict]]:
    """(size label, params) for the four sizes of a generator."""
    if gen in MAZES:
        extra = {"mix": {"newest": 50, "random": 50, "oldest": 0}} if gen == "maze.growing_tree" else {}
        return [("small", {"w": 11, "h": 11, **extra}), ("medium", {"w": 63, "h": 63, "braid": 25, **extra}),
                ("large", {"w": 255, "h": 255}), ("limit", {"w": 1025, "h": 1025})]
    return {
        "cave.cellular": [("small", {"w": 16, "h": 16}), ("medium", {"w": 64, "h": 48}),
                          ("large", {"w": 256, "h": 256, "min_region": 5000}), ("limit", {"w": 1025, "h": 1025})],
        "terrain.fbm": [("small", {"w": 16, "h": 16, "octaves": 3, "scale": 8}),
                        ("medium", {"w": 64, "h": 64, "bands": [20000, 40000]}),
                        ("large", {"w": 256, "h": 256}), ("limit", {"w": 1025, "h": 1025, "octaves": 8, "scale": 256})],
        "path.td_route": [("small", {"w": 12, "h": 10, "min_len": 10, "max_len": 60}),
                          ("medium", {"w": 24, "h": 16, "spawns": 2}),
                          ("large", {"w": 64, "h": 48, "spawns": 3, "goal": "S", "min_len": 40, "max_len": 400, "max_turns": 30}),
                          ("limit", {"w": 128, "h": 128, "spawns": 3, "goal": "W", "min_len": 100, "max_len": 2000, "max_turns": 60})],
        "dungeon.bsp": [("small", {"w": 24, "h": 24, "min_room": 3, "max_depth": 2}), ("medium", {"w": 64, "h": 48}),
                        ("large", {"w": 200, "h": 160, "max_depth": 7, "corridor": "straight"}),
                        ("limit", {"w": 513, "h": 513, "max_depth": 10, "min_room": 5})],
        "dungeon.graph": [("small", {"rooms": 6, "w": 40, "h": 40}), ("medium", {"rooms": 12}),
                          ("large", {"rooms": 32, "w": 160, "h": 160, "loop_ratio": 30}),
                          ("limit", {"rooms": 64, "w": 512, "h": 512, "min_size": 6, "max_size": 20})],
        "wfc.tiled": [("small", {"w": 8, "h": 8, "tileset": "paths"}), ("medium", {"w": 24, "h": 24, "tileset": "pipes"}),
                      ("large", {"w": 64, "h": 64, "tileset": "dungeon", "max_backtracks": 1000}),
                      ("limit", {"w": 128, "h": 128, "tileset": "paths"})],
        "building.floorplan": [("small", {"w": 6, "h": 5, "floors": 1, "rooms": [{"type": "living", "min_area": 4}, {"type": "storage", "min_area": 2}]}),
                               ("medium", {}),
                               ("large", {"w": 16, "h": 12, "floors": 3, "entrance_side": "E",
                                          "rooms": json.loads((FIXTURES / "buildings" / "inn.json").read_text())["rooms"]}),
                               ("limit", {"w": 32, "h": 32, "floors": 4, "entrance_side": "N",
                                          "rooms": json.loads((FIXTURES / "buildings" / "warehouse.json").read_text())["rooms"]})],
    }[gen]


def canonical(obj) -> str:
    return json.dumps(obj, sort_keys=True, separators=(",", ":"), ensure_ascii=False)


def generate(pgk: str, request: dict) -> str:
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "request.json"
        path.write_text(canonical(request), encoding="utf-8")
        out = subprocess.run([pgk, "gen", str(path)], capture_output=True, check=False)
    if out.returncode not in (0, 3, 4):
        raise RuntimeError(f"pgk failed: {out.stderr.decode()}")
    return out.stdout.decode().rstrip("\n")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--pgk", required=True, help="path to a pgk binary (C# or C++)")
    args = ap.parse_args()
    args.pgk = str(pathlib.Path(args.pgk).resolve())
    generators = subprocess.run([args.pgk, "list"], capture_output=True, check=True).stdout.decode().split()
    assert len(generators) == 13, generators
    (FIXTURES / "full").mkdir(parents=True, exist_ok=True)
    lines = []
    full = 0
    for gen in generators:
        for label, params in sizes(gen):
            for seed in SEEDS:
                cid = f"{gen}/{label}/{seed}"
                req = {"schema": "procgen-request.v1", "generator": gen, "seed": seed, "params": params}
                result = generate(args.pgk, req)
                digest = hashlib.sha256(result.encode()).hexdigest()
                status = json.loads(result)["status"]
                lines.append(canonical({"id": cid, "request": req, "hash": digest, "status": status}))
                if label == "small" and seed in ("0", "42"):
                    (FIXTURES / "full" / f"{gen}.{seed}.json").write_text(
                        json.dumps(json.loads(result), indent=1, sort_keys=True, ensure_ascii=False) + "\n", encoding="utf-8")
                    full += 1
    (FIXTURES / "golden.jsonl").write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {len(lines)} golden cases and {full} full results")
    return 0


if __name__ == "__main__":
    sys.exit(main())
