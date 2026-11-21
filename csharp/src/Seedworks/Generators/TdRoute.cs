using System;
using System.Collections.Generic;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

/// <summary>path.td_route (spec §7): tower-defense routes with spawns, goal and build slots.</summary>
internal sealed class TdRoute : Generator
{
    private const int Budget = 100000;

    private sealed record Opt(int W, int H, int Spawns, int Goal, int MinLen, int MaxLen, int MaxTurns, int Buildable);

    public override string Id => "path.td_route";

    public override object Parse(Params p)
    {
        int w = p.Int("w", 24, 8, 128), h = p.Int("h", 16, 8, 128);
        int spawns = p.Int("spawns", 1, 1, 3);
        string goal = p.Enum("goal", "E", "N", "E", "S", "W");
        int minLen = p.Int("min_len", 20, 2, 16384), maxLen = p.Int("max_len", 200, 2, 16384);
        int maxTurns = p.Int("max_turns", 12, 0, 1000);
        int ratio = p.Int("buildable_ratio", 40, 0, 100);
        if (p.Ok("min_len") && p.Ok("max_len") && minLen > maxLen) p.Error("min_len", "order");
        return new Opt(w, h, spawns, Dir.Parse(goal), minLen, maxLen, maxTurns, ratio);
    }

    private sealed class Ctx
    {
        public int W, H;
        public Opt O = null!;
        public Pcg32 Rng = null!;
        public bool[] InR = null!;
        public bool[] OnPath = null!;
        public long Expansions;
        public int Attempts;
        // DFS frames
        public int[] FCell = null!, FPrev = null!, FLen = null!, FTurns = null!, FNext = null!, FDirs = null!;
    }

    private static int EdgeLen(Ctx c, int side) => side == 0 || side == 2 ? c.W : c.H;

    private static int EdgeCell(Ctx c, int side, int p) => side switch
    {
        0 => p,
        1 => (p * c.W) + c.W - 1,
        2 => ((c.H - 1) * c.W) + p,
        _ => p * c.W,
    };

    private static bool Border(Ctx c, int i)
    {
        int x = i % c.W, y = i / c.W;
        return x == 0 || y == 0 || x == c.W - 1 || y == c.H - 1;
    }

    private static int Step(Ctx c, int i, int d)
    {
        int x = (i % c.W) + Dir.Dx[d], y = (i / c.W) + Dir.Dy[d];
        if (x < 0 || y < 0 || x >= c.W || y >= c.H) return -1;
        return (y * c.W) + x;
    }

    private static void Enter(Ctx c, ref int sp, int cell, int prev, int len, int turns)
    {
        c.FCell[sp] = cell; c.FPrev[sp] = prev; c.FLen[sp] = len; c.FTurns[sp] = turns; c.FNext[sp] = 0;
        int b = sp * 4;
        for (int d = 0; d < 4; d++) c.FDirs[b + d] = d;
        // shuffle(dirs) — Fisher-Yates descending on the 4 slots of this frame
        for (int i = 3; i >= 1; i--)
        {
            int j = (int)c.Rng.Bounded((uint)(i + 1));
            (c.FDirs[b + i], c.FDirs[b + j]) = (c.FDirs[b + j], c.FDirs[b + i]);
        }
        c.OnPath[cell] = true;
        sp++;
    }

    /// <summary>Main route DFS; returns the path or null.</summary>
    private static List<int>? SearchMain(Ctx c, int start, int target)
    {
        int tx = target % c.W, ty = target / c.W;
        int sp = 0;
        long exp = 0;
        Enter(c, ref sp, start, -1, 1, 0);
        while (sp > 0)
        {
            int f = sp - 1;
            if (c.FNext[f] == 4) { c.OnPath[c.FCell[f]] = false; sp--; continue; }
            int cell = c.FCell[f];
            int d = c.FDirs[(f * 4) + c.FNext[f]++];
            int n = Step(c, cell, d);
            if (n < 0 || c.OnPath[n]) continue;
            if (n != target && Border(c, n)) continue;
            int prev = c.FPrev[f];
            int nt = c.FTurns[f] + (prev != -1 && d != prev ? 1 : 0);
            if (nt > c.O.MaxTurns) continue;
            int nl = c.FLen[f] + 1;
            if (nl > c.O.MaxLen) continue;
            if (n != target && nl + Math.Abs((n % c.W) - tx) + Math.Abs((n / c.W) - ty) > c.O.MaxLen) continue;
            if (n == target && nl < c.O.MinLen) continue;
            if (TouchesOwn(c, n, cell)) continue;
            exp++;
            if (exp > Budget) { c.Expansions += exp; Clear(c, sp); return null; }
            if (n == target)
            {
                c.Expansions += exp;
                var path = new List<int>(sp + 1);
                for (int i = 0; i < sp; i++) path.Add(c.FCell[i]);
                path.Add(n);
                Clear(c, sp);
                return path;
            }
            Enter(c, ref sp, n, d, nl, nt);
        }
        c.Expansions += exp;
        return null;
    }

    /// <summary>Branch DFS until it joins the route set R.</summary>
    private static List<int>? SearchBranch(Ctx c, int start)
    {
        int sp = 0;
        long exp = 0;
        Enter(c, ref sp, start, -1, 1, 0);
        while (sp > 0)
        {
            int f = sp - 1;
            if (c.FNext[f] == 4) { c.OnPath[c.FCell[f]] = false; sp--; continue; }
            int cell = c.FCell[f];
            int d = c.FDirs[(f * 4) + c.FNext[f]++];
            int n = Step(c, cell, d);
            if (n < 0 || c.OnPath[n]) continue;
            if (c.InR[n]) { c.Expansions += exp; return Collect(c, sp, -1); }
            if (Border(c, n)) continue;
            int prev = c.FPrev[f];
            int nt = c.FTurns[f] + (prev != -1 && d != prev ? 1 : 0);
            if (nt > c.O.MaxTurns) continue;
            int nl = c.FLen[f] + 1;
            if (nl > c.O.MaxLen) continue;
            if (TouchesOwn(c, n, cell)) continue;
            int q = 0;
            for (int dd = 0; dd < 4; dd++)
            {
                int m = Step(c, n, dd);
                if (m >= 0 && c.InR[m]) q++;
            }
            if (q > 1) continue;
            exp++;
            if (exp > Budget) { c.Expansions += exp; Clear(c, sp); return null; }
            if (q == 1) { c.Expansions += exp; return Collect(c, sp, n); }
            Enter(c, ref sp, n, d, nl, nt);
        }
        c.Expansions += exp;
        return null;
    }

    private static List<int> Collect(Ctx c, int sp, int extra)
    {
        var path = new List<int>(sp + 1);
        for (int i = 0; i < sp; i++) path.Add(c.FCell[i]);
        if (extra >= 0) path.Add(extra);
        Clear(c, sp);
        return path;
    }

    private static void Clear(Ctx c, int sp)
    {
        for (int i = 0; i < sp; i++) c.OnPath[c.FCell[i]] = false;
    }

    private static bool TouchesOwn(Ctx c, int n, int from)
    {
        for (int d = 0; d < 4; d++)
        {
            int m = Step(c, n, d);
            if (m >= 0 && m != from && c.OnPath[m]) return true;
        }
        return false;
    }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        var c = new Ctx { W = o.W, H = o.H, O = o, Rng = rng };
        int n = o.W * o.H;
        c.InR = new bool[n];
        c.OnPath = new bool[n];
        c.FCell = new int[n]; c.FPrev = new int[n]; c.FLen = new int[n]; c.FTurns = new int[n]; c.FNext = new int[n];
        c.FDirs = new int[n * 4];

        int s0 = Dir.Opposite(o.Goal);
        List<int>? main = null;
        int spawn0 = -1, target = -1;
        for (int a = 0; a < 4 && main is null; a++)
        {
            c.Attempts++;
            spawn0 = EdgeCell(c, s0, rng.Range(1, EdgeLen(c, s0) - 2));
            target = EdgeCell(c, o.Goal, rng.Range(1, EdgeLen(c, o.Goal) - 2));
            main = SearchMain(c, spawn0, target);
        }
        if (main is null) { Fail(r, c); return; }
        foreach (int i in main) c.InR[i] = true;
        int turns = 0;
        for (int i = 2; i < main.Count; i++)
        {
            int d1 = main[i - 1] - main[i - 2], d2 = main[i] - main[i - 1];
            if (d1 != d2) turns++;
        }
        var spawnCells = new List<int> { spawn0 };
        int branchCells = 0;
        for (int k = 1; k < o.Spawns; k++)
        {
            int side = k == 1 ? (s0 + 1) & 3 : (s0 + 3) & 3;
            List<int>? br = null;
            int start = -1;
            for (int a = 0; a < 4 && br is null; a++)
            {
                c.Attempts++;
                start = EdgeCell(c, side, rng.Range(2, EdgeLen(c, side) - 3));
                bool bad = c.InR[start];
                for (int d = 0; d < 4 && !bad; d++)
                {
                    int m = Step(c, start, d);
                    if (m >= 0 && c.InR[m]) bad = true;
                }
                if (bad) continue;
                br = SearchBranch(c, start);
            }
            if (br is null) { Fail(r, c); return; }
            foreach (int i in br) c.InR[i] = true;
            branchCells += br.Count;
            spawnCells.Add(start);
        }
        var tiles = new byte[n];
        int rCount = 0;
        for (int i = 0; i < n; i++) if (c.InR[i]) { tiles[i] = 1; rCount++; }
        var near = new bool[n];
        for (int i = 0; i < n; i++)
        {
            if (!c.InR[i]) continue;
            int x = i % o.W, y = i / o.W;
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx >= 0 && ny >= 0 && nx < o.W && ny < o.H) near[(ny * o.W) + nx] = true;
                }
            }
        }
        var cand = new int[n];
        int cc = 0;
        for (int i = 0; i < n; i++) if (near[i] && !c.InR[i]) cand[cc++] = i;
        rng.Shuffle(cand, cc);
        int targetCount = (n - rCount) * o.Buildable / 100;
        int take = Math.Min(targetCount, cc);
        for (int i = 0; i < take; i++) tiles[cand[i]] = 2;

        r.SetGrid(o.W, o.H, Result.Legend("empty", "path", "buildable"), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(tiles))));
        foreach (int s in spawnCells) r.Marker("spawn", s % o.W, s / o.W);
        r.Marker("goal", target % o.W, target / o.W);
        r.Stat("length", main.Count);
        r.Stat("turns", turns);
        r.Stat("branch_cells", branchCells);
        r.Stat("buildable", take);
        r.Stat("expansions", c.Expansions);
        r.Stat("attempts", c.Attempts);
    }

    private static void Fail(Result r, Ctx c)
    {
        r.Contradiction();
        r.Stat("expansions", c.Expansions);
        r.Stat("attempts", c.Attempts);
    }
}
