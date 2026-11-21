"""Black-box comparison of the C++ and C# pgk CLIs (Python stdlib only).

Usage: python -I cpp/tools/compare_with_csharp.py [--cpp PATH] [--csharp PATH]
Compares the stdout bytes and exit code of `pgk gen <file>` for every case, plus
`pgk hashes` over all single-line cases. Exit 0 when there are no mismatches.
"""
import argparse
import json
import os
import pathlib
import subprocess
import sys
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
MAIN = ROOT.parent / "l34-procgen-core"
EXE = "pgk.exe" if os.name == "nt" else "pgk"
DEF_CPP = ROOT / "cpp" / "build" / EXE
DEF_CS = MAIN / "csharp" / "src" / "Seedworks.Cli" / "bin" / "Release" / "net10.0" / EXE

GENERATORS = ["maze.backtracker", "maze.prim", "maze.kruskal", "maze.wilson", "maze.eller", "maze.growing_tree",
              "cave.cellular", "terrain.fbm", "path.td_route", "dungeon.bsp", "dungeon.graph", "wfc.tiled",
              "building.floorplan"]
SEEDS = ["0", "1", "42", "4294967303", "18446744073709551615"]


def req(gen, seed="7", params=None, **extra):
    r = {"schema": "procgen-request.v1", "generator": gen, "seed": seed}
    if params is not None:
        r["params"] = params
    r.update(extra)
    return json.dumps(r, separators=(",", ":"))


def tile(name, sockets, weight=1):
    return {"name": name, "weight": weight, "sockets": sockets}


def valid_cases():
    out = []
    for g in GENERATORS:
        for s in SEEDS:
            out.append((f"{g}/default/{s}", req(g, s)))
    small = []
    for g in GENERATORS[:6]:
        small += [(g, {"w": 11, "h": 11}), (g, {"w": 11, "h": 11, "braid": 50}), (g, {"w": 5, "h": 7, "braid": 100})]
    for mix in ({"newest": 100}, {"random": 100}, {"oldest": 100}, {"newest": 30, "random": 20, "oldest": 50}):
        small.append(("maze.growing_tree", {"w": 21, "h": 15, "mix": mix}))
    small += [
        ("cave.cellular", {"w": 16, "h": 16}),
        ("cave.cellular", {"w": 16, "h": 16, "fill": 70, "min_region": 200}),
        ("cave.cellular", {"w": 8, "h": 8, "fill": 0, "steps": 0}),
        ("cave.cellular", {"w": 20, "h": 12, "fill": 100}),
        ("terrain.fbm", {"w": 32, "h": 32}),
        ("terrain.fbm", {"w": 32, "h": 32, "bands": [100, 30000, 65535]}),
        ("terrain.fbm", {"w": 17, "h": 9, "octaves": 8, "scale": 1, "bands": [32768]}),
        ("terrain.fbm", {"w": 40, "h": 3, "octaves": 1, "scale": 1024, "bands": [16384, 24576, 32768, 45056, 53248]}),
        ("path.td_route", {"w": 12, "h": 10, "spawns": 3}),
        ("path.td_route", {"w": 12, "h": 10, "spawns": 2, "goal": "N"}),
        ("path.td_route", {"w": 30, "h": 20, "spawns": 3, "goal": "W", "max_turns": 30}),
        ("path.td_route", {"w": 8, "h": 8, "min_len": 60, "max_len": 64}),
        ("path.td_route", {"w": 16, "h": 16, "goal": "S", "max_turns": 0}),
        ("path.td_route", {"w": 128, "h": 128, "min_len": 5000, "max_len": 9000, "max_turns": 1000}),
        ("dungeon.bsp", {"w": 24, "h": 24, "corridor": "straight"}),
        ("dungeon.bsp", {"w": 80, "h": 40, "corridor": "straight", "max_depth": 6, "min_room": 3}),
        ("dungeon.bsp", {"w": 16, "h": 16, "min_room": 10}),
        ("dungeon.graph", {"rooms": 6, "w": 40, "h": 40}),
        ("dungeon.graph", {"rooms": 64, "w": 32, "h": 32}),
        ("dungeon.graph", {"rooms": 4, "w": 32, "h": 32, "min_size": 2, "max_size": 2, "loop_ratio": 100}),
        ("dungeon.graph", {"rooms": 30, "w": 200, "h": 200, "loop_ratio": 60}),
        ("dungeon.graph", {"rooms": 4, "w": 512, "h": 32, "min_size": 32, "max_size": 32}),
    ]
    for ts in ("paths", "pipes", "dungeon"):
        small.append(("wfc.tiled", {"w": 8, "h": 8, "tileset": ts}))
    small.append(("wfc.tiled", {"w": 8, "h": 8, "tileset": {"tiles": [
        tile("a", [0, 1, 0, 1], 3), tile("b", [1, 0, 1, 0]), tile("c_2", [1, 1, 1, 1], 5)]}}))
    small.append(("wfc.tiled", {"w": 6, "h": 6, "tileset": {"tiles": [tile("x", [0, 1, 2, 3])]}, "max_backtracks": 5}))
    small.append(("wfc.tiled", {"w": 5, "h": 5, "tileset": {"tiles": [
        tile("p", [0, 1, 2, 3]), tile("q", [2, 3, 0, 1]), tile("r", [9, 9, 9, 9])]}}))
    small.append(("wfc.tiled", {"w": 30, "h": 30, "tileset": "dungeon", "max_backtracks": 0}))
    small += [
        ("building.floorplan", {}),
        ("building.floorplan", {"floors": 4}),
        ("building.floorplan", {"entrance_side": "E"}),
        ("building.floorplan", {"entrance_side": "W", "w": 12, "h": 9, "floors": 3}),
        ("building.floorplan", {"entrance_side": "N", "w": 5, "h": 5, "floors": 1}),
        ("building.floorplan", {"w": 5, "h": 5, "floors": 1, "rooms": [{"type": "guard", "min_area": 256}]}),
        ("building.floorplan", {"w": 5, "h": 5, "floors": 3, "rooms": [{"min_area": 10, "type": "office"}] * 5}),
    ]
    for name in sorted((ROOT / "spec" / "fixtures" / "buildings").glob("*.json")):
        b = json.loads(name.read_text(encoding="utf-8"))
        small.append(("building.floorplan", {k: v for k, v in b.items() if k != "name"}))
    for i, (g, p) in enumerate(small):
        for s in ("0", "42"):
            out.append((f"{g}/small{i}/{s}", req(g, s, p)))
    return out


def invalid_cases():
    nest = lambda n: '{"a":' * (n - 1) + "{}" + "}" * (n - 1)  # n nested objects
    w = "maze.wilson"
    inv = [
        ("bad-json", "{"), ("empty", ""), ("trailing", req(w) + "x"), ("bom", "﻿" + req(w)),
        ("comment", "/*x*/" + req(w)), ("trailing-comma", '{"a":1,}'),
        ("depth17", nest(17)), ("depth16", nest(16)),
        ("dup", '{"schema":"procgen-request.v1","schema":"x"}'),
        ("dup-escaped", '{"a":1,"\\u0061":2}'),
        ("dup-then-depth", '{"a":1,"a":' + "[" * 20 + "]" * 20 + "}"),
        ("depth-then-dup", '{"b":' + "[" * 20 + "]" * 20 + ',"b":1}'),
        ("syntax-then-depth", '{"a":tru,"b":' + "[" * 20 + "]" * 20 + "}"),
        ("top-array", "[]"), ("top-number", "5"), ("top-string", '"x"'),
        ("lone-surrogate", '{"a":"\\ud800"}'), ("low-surrogate", '{"a":"\\udc00"}'),
        ("pair-ok", req(w, params={"😀": 1})),
        ("raw-control", '{"a":"\x01"}'), ("bad-escape", '{"a":"\\x"}'), ("leading-zero", '{"a":01}'),
        ("no-schema", '{"generator":"maze.wilson","seed":"1"}'),
        ("wrong-schema", req(w, schema="procgen-request.v2")),
        ("unknown-gen", req("maze.nope")), ("gen-number", '{"schema":"procgen-request.v1","generator":5,"seed":"1"}'),
        ("seed-01", req(w, "01")), ("seed-neg", req(w, "-1")),
        ("seed-overflow", req(w, "18446744073709551616")), ("seed-int", req(w).replace('"7"', "7")),
        ("seed-empty", req(w, "")), ("seed-max", req(w, "18446744073709551615", {"w": 5, "h": 5})),
        ("params-array", req(w, params=[])), ("params-null", req(w, params=None) [:-1] + ',"params":null}'),
        ("extra-key", req(w, foo=1)),
        ("w-even", req(w, params={"w": 10})), ("w-float", req(w, params={"w": 11.0})),
        ("w-exp", '{"schema":"procgen-request.v1","generator":"maze.wilson","seed":"1","params":{"w":1e1}}'),
        ("w-string", req(w, params={"w": "11"})), ("w-neg-zero", req(w, params={"w": 0}).replace(":0}", ":-0}")),
        ("w-range", req(w, params={"w": 3, "h": 2000})), ("w-even-range", req(w, params={"w": 1026})),
        ("w-huge", '{"schema":"procgen-request.v1","generator":"maze.wilson","seed":"1","params":{"w":99999999999999999999}}'),
        ("unknown-param", req("cave.cellular", params={"zzz": 1, "aaa": 2})),
        ("mix-sum", req("maze.growing_tree", params={"mix": {"newest": 50}})),
        ("mix-key", req("maze.growing_tree", params={"mix": {"newest": 50, "x": 50}})),
        ("mix-range", req("maze.growing_tree", params={"mix": {"newest": 150}})),
        ("mix-type", req("maze.growing_tree", params={"mix": [1]})),
        ("mix-on-wilson", req(w, params={"mix": {"newest": 100}})),
        ("bands-order", req("terrain.fbm", params={"bands": [5, 5]})), ("bands-empty", req("terrain.fbm", params={"bands": []})),
        ("bands-type", req("terrain.fbm", params={"bands": [1, "a"]})), ("bands-range", req("terrain.fbm", params={"bands": [70000]})),
        ("bands-long", req("terrain.fbm", params={"bands": list(range(16))})),
        ("td-order", req("path.td_route", params={"min_len": 50, "max_len": 40})),
        ("td-order-bad-max", req("path.td_route", params={"min_len": 50, "max_len": 1})),
        ("td-goal", req("path.td_route", params={"goal": "X"})), ("td-goal-type", req("path.td_route", params={"goal": 1})),
        ("bsp-too-large", req("dungeon.bsp", params={"w": 16, "min_room": 20})),
        ("bsp-too-large-badw", req("dungeon.bsp", params={"w": 2, "min_room": 20})),
        ("bsp-corridor", req("dungeon.bsp", params={"corridor": "zigzag"})),
        ("graph-order", req("dungeon.graph", params={"min_size": 9, "max_size": 3})),
        ("wfc-ts-name", req("wfc.tiled", params={"tileset": "nope"})), ("wfc-ts-type", req("wfc.tiled", params={"tileset": 3})),
        ("wfc-ts-dupname", req("wfc.tiled", params={"tileset": {"tiles": [tile("a", [0, 0, 0, 0])] * 2}})),
        ("wfc-ts-extra", req("wfc.tiled", params={"tileset": {"tiles": [tile("a", [0, 0, 0, 0])], "x": 1}})),
        ("wfc-ts-badname", req("wfc.tiled", params={"tileset": {"tiles": [tile("A", [0, 0, 0, 0])]}})),
        ("wfc-ts-weight", req("wfc.tiled", params={"tileset": {"tiles": [tile("a", [0, 0, 0, 0], 0)]}})),
        ("wfc-ts-sockets", req("wfc.tiled", params={"tileset": {"tiles": [tile("a", [0, 0, 256, 0])]}})),
        ("wfc-ts-empty", req("wfc.tiled", params={"tileset": {"tiles": []}})),
        ("bld-rooms", req("building.floorplan", params={"rooms": [{"type": "attic", "min_area": 3}]})),
        ("bld-rooms-type", req("building.floorplan", params={"rooms": 5})),
        ("bld-rooms-empty", req("building.floorplan", params={"rooms": []})),
        ("bld-rooms-extra", req("building.floorplan", params={"rooms": [{"type": "bath", "min_area": 3, "x": 1}]})),
        ("many-errors", req("nope", "x", [], schema="y", zz=1)),
        ("invalid-and-params", req(w, "x", {"w": 4, "q": 1})),
        ("too-large", req(w, "1", {"w": 11, "pad": "a" * 65536})),
    ]
    base = req(w, "1", {"w": 11, "h": 11})
    pad = 65536 - len(base) - len(',"pad":""')
    inv.append(("exactly-limit", base[:-1] + ',"pad":"' + "a" * pad + '"}'))
    inv.append(("limit-plus-one", base[:-1] + ',"pad":"' + "a" * (pad + 1) + '"}'))
    return [(f"invalid/{n}", t) for n, t in inv]


def fuzz_cases(n, seed=12345):
    """Random requests (mostly valid, some out of range) for a `hashes` comparison."""
    import random
    rnd = random.Random(seed)
    ri = rnd.randint
    odd = lambda lo, hi: ri(lo // 2, hi // 2) * 2 + 1
    types = ["living", "kitchen", "dining", "bedroom", "bath", "storage", "workshop", "office", "common", "guard", "lookout"]
    out = []
    for _ in range(n):
        g = rnd.choice(GENERATORS)
        if g.startswith("maze."):
            p = {"w": odd(5, 61), "h": odd(5, 61), "braid": ri(0, 100)}
            if g == "maze.growing_tree" and rnd.random() < 0.7:
                a = ri(0, 100); b = ri(0, 100 - a)
                p["mix"] = {"newest": a, "random": b, "oldest": 100 - a - b}
        elif g == "cave.cellular":
            p = {"w": ri(8, 60), "h": ri(8, 60), "fill": ri(30, 70), "steps": ri(0, 6), "birth": ri(3, 8),
                 "survive": ri(2, 8), "min_region": ri(0, 400)}
        elif g == "terrain.fbm":
            bands = sorted(rnd.sample(range(0, 65536), ri(1, 15)))
            p = {"w": ri(2, 70), "h": ri(2, 70), "octaves": ri(1, 8), "scale": ri(1, 200), "bands": bands}
        elif g == "path.td_route":
            w, h = ri(8, 40), ri(8, 40)
            mn = ri(2, 80)
            p = {"w": w, "h": h, "spawns": ri(1, 3), "goal": rnd.choice("NESW"), "min_len": mn,
                 "max_len": mn + ri(0, 300), "max_turns": ri(0, 40), "buildable_ratio": ri(0, 100)}
        elif g == "dungeon.bsp":
            p = {"w": ri(16, 120), "h": ri(16, 120), "min_room": ri(3, 8), "max_depth": ri(1, 7),
                 "corridor": rnd.choice(["L", "straight"])}
        elif g == "dungeon.graph":
            a = ri(2, 12)
            p = {"rooms": ri(4, 40), "w": ri(32, 160), "h": ri(32, 160), "min_size": a, "max_size": a + ri(0, 8),
                 "loop_ratio": ri(0, 100)}
        elif g == "wfc.tiled":
            p = {"w": ri(2, 30), "h": ri(2, 30), "max_backtracks": ri(0, 300)}
            if rnd.random() < 0.3:
                p["tileset"] = {"tiles": [tile(f"t{k}", [ri(0, 2) for _ in range(4)], ri(1, 20)) for k in range(ri(1, 10))]}
            else:
                p["tileset"] = rnd.choice(["paths", "pipes", "dungeon"])
        else:
            p = {"w": ri(5, 20), "h": ri(5, 20), "floors": ri(1, 4), "entrance_side": rnd.choice("NESW"),
                 "rooms": [{"type": rnd.choice(types), "min_area": ri(1, 30)} for _ in range(ri(1, 10))]}
        for k in list(p):
            if rnd.random() < 0.15:
                del p[k]
        if rnd.random() < 0.05:
            p["w"] = ri(-5, 2000)
        out.append(req(g, str(rnd.getrandbits(64)), p))
    return out


# Differences analysed in cpp/SPEC-FINDINGS.md (C# side believed wrong); reported, not counted.
KNOWN = {"invalid/pair-ok": "F3 (C# stdout encoding)", "invalid/wfc-ts-type": "F2 (tileset wrong type)"}


def run(exe, args):
    p = subprocess.run([str(exe)] + args, capture_output=True)
    return p.returncode, p.stdout


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--cpp", default=str(DEF_CPP))
    ap.add_argument("--csharp", default=str(DEF_CS))
    ap.add_argument("--fuzz", type=int, default=3000, help="random requests compared via `hashes`")
    a = ap.parse_args()
    dotnet = MAIN / ".tools" / "dotnet"
    if dotnet.exists():
        os.environ.setdefault("DOTNET_ROOT", str(dotnet))
    cs = valid_cases() + invalid_cases()
    bad = 0
    with tempfile.TemporaryDirectory() as td:
        lines = []
        known_texts = set()
        for i, (cid, text) in enumerate(cs):
            f = pathlib.Path(td) / f"r{i}.json"
            f.write_bytes(text.encode("utf-8"))
            if "\n" not in text and "\r" not in text and text:
                lines.append(text)
            rc1, o1 = run(a.cpp, ["gen", str(f)])
            rc2, o2 = run(a.csharp, ["gen", str(f)])
            if rc1 != rc2 or o1 != o2:
                if cid in KNOWN:
                    known_texts.add(text)
                    print(f"KNOWN {cid}: {KNOWN[cid]}")
                    continue
                bad += 1
                print(f"MISMATCH {cid}: cpp rc={rc1} csharp rc={rc2}")
                print("  cpp:   ", o1[:400])
                print("  csharp:", o2[:400])
        hf = pathlib.Path(td) / "all.jsonl"
        hf.write_bytes(("\r\n".join(lines) + "\n\n").encode("utf-8"))
        h1 = run(a.cpp, ["hashes", str(hf)])
        h2 = run(a.csharp, ["hashes", str(hf)])
        for t, x, y in zip(lines, h1[1].splitlines(), h2[1].splitlines()):
            if x != y and t not in known_texts:
                bad += 1
                print("MISMATCH hashes:", t[:200])
        fz = fuzz_cases(a.fuzz)
        if fz:
            ff = pathlib.Path(td) / "fuzz.jsonl"
            ff.write_bytes("\n".join(fz).encode("utf-8"))
            f1 = run(a.cpp, ["hashes", str(ff)])[1].splitlines()
            f2 = run(a.csharp, ["hashes", str(ff)])[1].splitlines()
            fbad = [t for t, x, y in zip(fz, f1, f2) if x != y] + (["<line count differs>"] if len(f1) != len(f2) else [])
            statuses = {}
            for x in f1:
                st = x.split(b" ")[-1].decode()
                statuses[st] = statuses.get(st, 0) + 1
            for t in fbad[:20]:
                print("MISMATCH fuzz:", t)
            bad += len(fbad)
            print(f"fuzz: {len(fz)} requests, {len(fbad)} mismatches, statuses {statuses}")
    print(f"compared {len(cs)} gen cases + `hashes` over {len(lines)} lines: {bad} mismatches")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
