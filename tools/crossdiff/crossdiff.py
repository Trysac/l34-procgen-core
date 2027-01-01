#!/usr/bin/env python3
"""Cross-implementation diff (spec R4 §5): runs N random requests through two `pgk` binaries
and compares the canonical hashes line by line (`pgk hashes`). The first disagreement is shrunk
(smaller sizes and simpler parameters while it still disagrees) and saved to
evidence/local/crossdiff-found.jsonl; promote it to spec/fixtures/regressions.jsonl, which every run
checks first.

Usage:
  python -I tools/crossdiff/crossdiff.py --a <pgk-1> --b <pgk-2> [--count 10000] [--seed 1]
          [--out evidence/<date>/crossdiff.json]
Exit 0 when every hash agrees, 1 otherwise. Standard library only.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import random
import subprocess
import sys
import tempfile
import time

ROOT = pathlib.Path(__file__).resolve().parents[2]
MAZES = ["maze.backtracker", "maze.prim", "maze.kruskal", "maze.wilson", "maze.eller", "maze.growing_tree"]
ROOM_TYPES = ["living", "kitchen", "dining", "bedroom", "bath", "storage", "workshop", "office", "common", "guard", "lookout"]


def odd(r: random.Random, lo: int, hi: int) -> int:
    v = r.randint(lo, hi)
    return v if v % 2 == 1 else v + 1 if v + 1 <= hi else v - 1


def random_params(r: random.Random, gen: str) -> dict:
    if gen in MAZES:
        p = {"w": odd(r, 5, 129), "h": odd(r, 5, 129)}
        if r.random() < 0.4:
            p["braid"] = r.randint(0, 100)
        if gen == "maze.growing_tree" and r.random() < 0.7:
            a = r.randint(0, 100)
            b = r.randint(0, 100 - a)
            p["mix"] = {"newest": a, "random": b, "oldest": 100 - a - b}
        return p
    if gen == "cave.cellular":
        return {"w": r.randint(8, 128), "h": r.randint(8, 128), "fill": r.randint(30, 60), "steps": r.randint(0, 8),
                "birth": r.randint(3, 6), "survive": r.randint(2, 5), "min_region": r.choice([0, 1, 50, 500])}
    if gen == "terrain.fbm":
        p = {"w": r.randint(2, 128), "h": r.randint(2, 128), "octaves": r.randint(1, 8), "scale": r.randint(1, 128)}
        if r.random() < 0.3:
            p["bands"] = sorted(r.sample(range(0, 65536), r.randint(1, 15)))
        return p
    if gen == "path.td_route":
        w, h = r.randint(8, 48), r.randint(8, 48)
        lo = r.randint(2, w + h)
        return {"w": w, "h": h, "spawns": r.randint(1, 3), "goal": r.choice("NESW"), "min_len": lo,
                "max_len": r.randint(lo, lo + w * h // 2), "max_turns": r.randint(0, 40), "buildable_ratio": r.randint(0, 100)}
    if gen == "dungeon.bsp":
        mr = r.randint(3, 8)
        return {"w": r.randint(16, 128), "h": r.randint(16, 128), "min_room": mr, "max_depth": r.randint(1, 8),
                "corridor": r.choice(["L", "straight"])}
    if gen == "dungeon.graph":
        mn = r.randint(2, 8)
        return {"rooms": r.randint(4, 24), "w": r.randint(32, 128), "h": r.randint(32, 128), "min_size": mn,
                "max_size": r.randint(mn, 12), "loop_ratio": r.randint(0, 100)}
    if gen == "wfc.tiled":
        p = {"w": r.randint(2, 32), "h": r.randint(2, 32), "max_backtracks": r.choice([0, 10, 200, 2000])}
        if r.random() < 0.15:
            tiles = []
            for i in range(r.randint(1, 8)):
                tiles.append({"name": f"t{i}", "weight": r.randint(1, 20), "sockets": [r.randint(0, 2) for _ in range(4)]})
            p["tileset"] = {"tiles": tiles}
        else:
            p["tileset"] = r.choice(["paths", "pipes", "dungeon"])
        return p
    if gen == "building.floorplan":
        rooms = [{"type": r.choice(ROOM_TYPES), "min_area": r.randint(1, 20)} for _ in range(r.randint(1, 10))]
        return {"w": r.randint(5, 20), "h": r.randint(5, 20), "floors": r.randint(1, 4),
                "entrance_side": r.choice("NESW"), "rooms": rooms}
    raise ValueError(gen)


ODD_KEYS = ["zz_unknown", "\u00e9t\u00e9", "\uff01", "\U0001F600", "\ue000", "", "A", "w ", "\u0000x"]


def mutate(r: random.Random, req: dict) -> str:
    """Invalid or odd requests: wrong types, out-of-range values, unknown (also non-BMP) keys,
    compound errors inside one parameter, broken JSON."""
    kind = r.randint(0, 9)
    req = json.loads(json.dumps(req))
    p = req.setdefault("params", {})
    keys = list(p.keys()) or ["w"]
    k = r.choice(keys)
    if kind == 0:
        p[k] = r.choice([-1, 10**6, "x", 1.5, None, [], {}])
    elif kind == 1:
        for key in r.sample(ODD_KEYS, r.randint(1, 4)):
            p[key] = r.choice([1, "x", None])
    elif kind == 2:
        req["seed"] = r.choice(["01", "-1", "18446744073709551616", "", "1e3", 5])
    elif kind == 3:
        req["generator"] = r.choice(["maze", "MAZE.PRIM", 3, None])
    elif kind == 4:
        return json.dumps(req)[: r.randint(1, 40)]
    elif kind == 5:
        return json.dumps(req).replace("{", '{"schema":"x",', 1)
    elif kind == 7:
        p["mix"] = {r.choice(["newest", "random", "oldest", "foo"]): r.choice([-5, 50, 200, "x", 1.5]) for _ in range(3)}
        p["bands"] = r.choice([[1, "x"], [5, 3, 3], [70000], [], "x"])
    elif kind == 8:
        p["rooms"] = r.choice([[{"type": "spa", "min_area": 3}], [{"type": "bath"}], [], [{"type": "bath", "min_area": 999}]])
        p["tileset"] = r.choice([3, [], "lava", {"tiles": []}, {"tiles": [{"name": "A", "weight": 1, "sockets": [0, 0, 0, 0]}]}])
    elif kind == 9:
        req["algo_version"] = r.choice(["1", "2", 1, None])
    else:
        return json.dumps(req, separators=(",", ":"))[:-1] + ',"' + "a" * r.randint(1, 3) + '":[[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]]}'
    return json.dumps(req)


def make_requests(count: int, seed: int, generators: list[str]) -> list[str]:
    r = random.Random(seed)
    # Fixed regression cases first (reviews and earlier findings), then random ones.
    reg = ROOT / "spec" / "fixtures" / "regressions.jsonl"
    out = [l for l in reg.read_text(encoding="utf-8").splitlines() if l.strip()] if reg.exists() else []
    for i in range(count):
        gen = generators[i % len(generators)]
        req = {"schema": "procgen-request.v1", "generator": gen, "seed": str(r.getrandbits(64)), "params": random_params(r, gen)}
        out.append(mutate(r, req) if r.random() < 0.05 else json.dumps(req, separators=(",", ":")))
    return out


def run_hashes(pgk: str, lines: list[str]) -> list[str]:
    with tempfile.TemporaryDirectory() as tmp:
        path = pathlib.Path(tmp) / "requests.jsonl"
        path.write_bytes(("\n".join(lines) + "\n").encode("utf-8", "surrogatepass"))
        res = subprocess.run([pgk, "hashes", str(path)], capture_output=True, check=True)
    return res.stdout.decode().splitlines()


def shrink(a: str, b: str, line: str) -> str:
    """Greedy shrink: try halving numeric parameters while the two binaries still disagree."""
    try:
        req = json.loads(line)
    except json.JSONDecodeError:
        return line
    if not isinstance(req, dict) or not isinstance(req.get("params"), dict):
        return line
    improved = True
    while improved:
        improved = False
        for k, v in list(req["params"].items()):
            if isinstance(v, int) and not isinstance(v, bool) and v > 2:
                cand = json.loads(json.dumps(req))
                nv = v // 2
                if k in ("w", "h") and str(req.get("generator", "")).startswith("maze.") and nv % 2 == 0:
                    nv += 1
                cand["params"][k] = nv
                text = json.dumps(cand, separators=(",", ":"))
                ha, hb = run_hashes(a, [text])[0], run_hashes(b, [text])[0]
                if ha != hb:
                    req, improved = cand, True
    return json.dumps(req, separators=(",", ":"))


def shown_path(path: str) -> str:
    """Repo-relative path for the report, or the bare name outside the repo: reports are published."""
    root = pathlib.Path(__file__).resolve().parents[2]
    p = pathlib.Path(path)
    return p.relative_to(root).as_posix() if p.is_relative_to(root) else p.name


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--a", required=True)
    ap.add_argument("--b", required=True)
    ap.add_argument("--count", type=int, default=10000)
    ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--out")
    args = ap.parse_args()
    if args.out:
        pathlib.Path(args.out).unlink(missing_ok=True)  # never report a previous run
    a = str(pathlib.Path(args.a).resolve())
    b = str(pathlib.Path(args.b).resolve())
    generators = subprocess.run([a, "list"], capture_output=True, check=True).stdout.decode().split()
    lines = make_requests(args.count, args.seed, generators)
    t0 = time.time()
    ha = run_hashes(a, lines)
    t1 = time.time()
    hb = run_hashes(b, lines)
    t2 = time.time()
    assert len(ha) == len(hb) == len(lines), (len(ha), len(hb), len(lines))
    bad = [i for i in range(len(lines)) if ha[i] != hb[i]]
    statuses: dict[str, int] = {}
    for h in ha:
        parts = h.split(" ")
        s = parts[1] if len(parts) == 2 else "malformed"
        statuses[s] = statuses.get(s, 0) + 1
    report = {"requests": len(lines), "disagreements": len(bad), "seed": args.seed, "statuses": statuses,
              "seconds_a": round(t1 - t0, 2), "seconds_b": round(t2 - t1, 2), "a": shown_path(a), "b": shown_path(b)}
    if bad:
        first = lines[bad[0]]
        small = shrink(a, b, first)
        report["first"] = first
        report["shrunk"] = small
        # Candidates go to evidence/ (not spec/): a human promotes them to regressions.jsonl.
        found = ROOT / "evidence" / "local" / "crossdiff-found.jsonl"
        found.parent.mkdir(parents=True, exist_ok=True)
        known = set(found.read_text(encoding="utf-8").splitlines()) if found.exists() else set()
        if small not in known:
            with found.open("a", encoding="utf-8") as f:
                f.write(small + "\n")
    print(json.dumps(report, indent=1))
    if args.out:
        out = pathlib.Path(args.out)
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps(report, indent=1) + "\n", encoding="utf-8")
    return 0 if not bad else 1


if __name__ == "__main__":
    sys.exit(main())
