using System;
using System.Collections.Generic;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

internal readonly record struct Rect(int X, int Y, int W, int H)
{
    public int Cx => X + (W / 2);
    public int Cy => Y + (H / 2);
}

internal static class Carver
{
    public static void HLine(byte[] t, int w, int y, int x0, int x1)
    {
        int a = Math.Min(x0, x1), b = Math.Max(x0, x1);
        for (int x = a; x <= b; x++) t[(y * w) + x] = 1;
    }

    public static void VLine(byte[] t, int w, int x, int y0, int y1)
    {
        int a = Math.Min(y0, y1), b = Math.Max(y0, y1);
        for (int y = a; y <= b; y++) t[(y * w) + x] = 1;
    }

    /// <summary>Horizontal-first (or vertical-first) L between two points.</summary>
    public static void L(byte[] t, int w, int ax, int ay, int bx, int by, bool horizontalFirst)
    {
        if (horizontalFirst) { HLine(t, w, ay, ax, bx); VLine(t, w, bx, ay, by); }
        else { VLine(t, w, ax, ay, by); HLine(t, w, by, ax, bx); }
    }

    public static void Room(byte[] t, int w, Rect r)
    {
        for (int y = r.Y; y < r.Y + r.H; y++)
            for (int x = r.X; x < r.X + r.W; x++) t[(y * w) + x] = 1;
    }
}

/// <summary>dungeon.bsp (spec §8).</summary>
internal sealed class DungeonBsp : Generator
{
    private sealed record Opt(int W, int H, int MinRoom, int MaxDepth, bool Straight);

    public override string Id => "dungeon.bsp";

    public override object Parse(Params p)
    {
        int w = p.Int("w", 64, 16, 513), h = p.Int("h", 48, 16, 513);
        int minRoom = p.Int("min_room", 4, 3, 32), depth = p.Int("max_depth", 4, 1, 10);
        string corridor = p.Enum("corridor", "L", "L", "straight");
        if (p.Ok("w") && p.Ok("h") && p.Ok("min_room") && (w - 2 < minRoom + 2 || h - 2 < minRoom + 2)) p.Error("min_room", "too_large");
        return new Opt(w, h, minRoom, depth, corridor == "straight");
    }

    private sealed class Ctx
    {
        public Opt O = null!;
        public Pcg32 Rng = null!;
        public byte[] Tiles = null!;
        public List<Rect> Rooms = new();
        public List<Edge> Edges = new();
        public int MaxDepth;
    }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        var c = new Ctx { O = o, Rng = rng, Tiles = new byte[o.W * o.H] };
        Node(c, new Rect(1, 1, o.W - 2, o.H - 2), 0);
        foreach (var room in c.Rooms) Carver.Room(c.Tiles, o.W, room);
        // Corridors were carved during recursion into Tiles as well; rooms are carved again (idempotent).
        int floor = 0;
        foreach (byte b in c.Tiles) if (b == 1) floor++;
        r.SetGrid(o.W, o.H, Result.Legend("wall", "floor"), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(c.Tiles))));
        for (int i = 0; i < c.Rooms.Count; i++)
        {
            var rm = c.Rooms[i];
            r.Nodes.Add(new Seedworks.Core.Node(i, rm.X, rm.Y, rm.W, rm.H, 0, new List<string>()));
        }
        r.Edges.AddRange(c.Edges);
        r.Marker("start", c.Rooms[0].Cx, c.Rooms[0].Cy);
        r.Stat("rooms", c.Rooms.Count);
        r.Stat("corridors", c.Edges.Count);
        r.Stat("floor", floor);
        r.Stat("depth", c.MaxDepth);
    }

    /// <summary>Returns the [first, end) range of room indices of this subtree.</summary>
    private static (int, int) Node(Ctx c, Rect rect, int depth)
    {
        var o = c.O;
        int minp = o.MinRoom + 2;
        bool canV = rect.W >= 2 * minp, canH = rect.H >= 2 * minp;
        if (depth == o.MaxDepth || (!canV && !canH))
        {
            int rw = c.Rng.Range(o.MinRoom, rect.W - 2);
            int rh = c.Rng.Range(o.MinRoom, rect.H - 2);
            int x = rect.X + c.Rng.Range(1, rect.W - rw - 1);
            int y = rect.Y + c.Rng.Range(1, rect.H - rh - 1);
            int idx = c.Rooms.Count;
            c.Rooms.Add(new Rect(x, y, rw, rh));
            Carver.Room(c.Tiles, o.W, c.Rooms[idx]);
            if (depth > c.MaxDepth) c.MaxDepth = depth;
            return (idx, idx + 1);
        }
        bool vertical;
        if (canV && canH)
        {
            if (rect.W * 4 > rect.H * 5) vertical = true;
            else if (rect.H * 4 > rect.W * 5) vertical = false;
            else vertical = c.Rng.Bounded(2) == 0;
        }
        else vertical = canV;
        Rect first, second;
        if (vertical)
        {
            int s = c.Rng.Range(minp, rect.W - minp);
            first = new Rect(rect.X, rect.Y, s, rect.H);
            second = new Rect(rect.X + s, rect.Y, rect.W - s, rect.H);
        }
        else
        {
            int s = c.Rng.Range(minp, rect.H - minp);
            first = new Rect(rect.X, rect.Y, rect.W, s);
            second = new Rect(rect.X, rect.Y + s, rect.W, rect.H - s);
        }
        var (a0, a1) = Node(c, first, depth + 1);
        var (b0, b1) = Node(c, second, depth + 1);
        int bi = -1, bj = -1, best = int.MaxValue;
        for (int i = a0; i < a1; i++)
        {
            for (int j = b0; j < b1; j++)
            {
                var ra = c.Rooms[i]; var rb = c.Rooms[j];
                int dist = Math.Abs(ra.Cx - rb.Cx) + Math.Abs(ra.Cy - rb.Cy);
                if (dist < best) { best = dist; bi = i; bj = j; }
            }
        }
        Corridor(c, c.Rooms[bi], c.Rooms[bj]);
        c.Edges.Add(new Edge(Math.Min(bi, bj), Math.Max(bi, bj), "corridor", null));
        return (a0, b1);
    }

    private static void Corridor(Ctx c, Rect a, Rect b)
    {
        int w = c.O.W;
        if (!c.O.Straight)
        {
            bool hf = c.Rng.Bounded(2) == 0;
            Carver.L(c.Tiles, w, a.Cx, a.Cy, b.Cx, b.Cy, hf);
            return;
        }
        int lo = Math.Max(a.X, b.X), hi = Math.Min(a.X + a.W - 1, b.X + b.W - 1);
        if (lo <= hi) { Carver.VLine(c.Tiles, w, (lo + hi) / 2, a.Cy, b.Cy); return; }
        lo = Math.Max(a.Y, b.Y); hi = Math.Min(a.Y + a.H - 1, b.Y + b.H - 1);
        if (lo <= hi) { Carver.HLine(c.Tiles, w, (lo + hi) / 2, a.Cx, b.Cx); return; }
        Carver.L(c.Tiles, w, a.Cx, a.Cy, b.Cx, b.Cy, true);
    }
}

/// <summary>dungeon.graph (spec §9): rooms, Delaunay, MST + loops, start/boss/key/treasure.</summary>
internal sealed class DungeonGraph : Generator
{
    private sealed record Opt(int Rooms, int W, int H, int MinSize, int MaxSize, int LoopRatio);

    public override string Id => "dungeon.graph";

    public override object Parse(Params p)
    {
        int rooms = p.Int("rooms", 12, 4, 64);
        int w = p.Int("w", 64, 32, 512), h = p.Int("h", 64, 32, 512);
        int mn = p.Int("min_size", 4, 2, 32), mx = p.Int("max_size", 8, 2, 32);
        int loops = p.Int("loop_ratio", 15, 0, 100);
        if (p.Ok("min_size") && p.Ok("max_size") && mn > mx) p.Error("min_size", "order");
        return new Opt(rooms, w, h, mn, mx, loops);
    }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        var rooms = new List<Rect>();
        for (int i = 0; i < o.Rooms; i++)
        {
            bool placed = false;
            for (int t = 0; t < 200 && !placed; t++)
            {
                int rw = rng.Range(o.MinSize, o.MaxSize), rh = rng.Range(o.MinSize, o.MaxSize);
                if (o.W - rw - 1 < 1 || o.H - rh - 1 < 1) continue;
                int x = rng.Range(1, o.W - rw - 1), y = rng.Range(1, o.H - rh - 1);
                bool ok = true;
                foreach (var b in rooms)
                {
                    if (x - 2 < b.X + b.W && b.X < x + rw + 2 && y - 2 < b.Y + b.H && b.Y < y + rh + 2) { ok = false; break; }
                }
                if (ok) { rooms.Add(new Rect(x, y, rw, rh)); placed = true; }
            }
            if (!placed)
            {
                r.Contradiction();
                r.Stat("placed", rooms.Count);
                return;
            }
        }
        int n = rooms.Count;
        var px = new long[n]; var py = new long[n];
        for (int i = 0; i < n; i++) { px[i] = rooms[i].Cx; py[i] = rooms[i].Cy; }
        var edgeSet = new SortedSet<long>();
        bool anyTri = false;
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                for (int k = j + 1; k < n; k++)
                {
                    long orient = ((px[j] - px[i]) * (py[k] - py[i])) - ((py[j] - py[i]) * (px[k] - px[i]));
                    if (orient == 0) continue;
                    int b = j, c = k;
                    if (orient < 0) { b = k; c = j; }
                    bool empty = true;
                    for (int m = 0; m < n && empty; m++)
                    {
                        if (m == i || m == j || m == k) continue;
                        if (InCircle(px[i], py[i], px[b], py[b], px[c], py[c], px[m], py[m]) > 0) empty = false;
                    }
                    if (!empty) continue;
                    anyTri = true;
                    edgeSet.Add(Key(i, j)); edgeSet.Add(Key(j, k)); edgeSet.Add(Key(i, k));
                }
            }
        }
        if (!anyTri)
        {
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int cmp = px[a].CompareTo(px[b]);
                if (cmp != 0) return cmp;
                cmp = py[a].CompareTo(py[b]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });
            for (int i = 0; i + 1 < n; i++) edgeSet.Add(Key(Math.Min(order[i], order[i + 1]), Math.Max(order[i], order[i + 1])));
        }
        var cand = new List<(long Wt, int A, int B)>();
        foreach (long key in edgeSet)
        {
            int a = (int)(key >> 32), b = (int)(key & 0xFFFFFFFF);
            long dx = px[a] - px[b], dy = py[a] - py[b];
            cand.Add(((dx * dx) + (dy * dy), a, b));
        }
        cand.Sort((x, y) =>
        {
            int cmp = x.Wt.CompareTo(y.Wt);
            if (cmp != 0) return cmp;
            cmp = x.A.CompareTo(y.A);
            return cmp != 0 ? cmp : x.B.CompareTo(y.B);
        });
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;
        var final = new List<(int A, int B, string Kind)>();
        var rest = new List<(int A, int B)>();
        foreach (var e in cand)
        {
            int ra = Find(parent, e.A), rb = Find(parent, e.B);
            if (ra != rb) { parent[ra] = rb; final.Add((e.A, e.B, "mst")); }
            else rest.Add((e.A, e.B));
        }
        int mstEdges = final.Count, loops = 0;
        foreach (var e in rest)
        {
            if (rng.Chance(o.LoopRatio)) { final.Add((e.A, e.B, "loop")); loops++; }
        }
        var adj = new List<int>[n];
        for (int i = 0; i < n; i++) adj[i] = new List<int>();
        foreach (var e in final) { adj[e.A].Add(e.B); adj[e.B].Add(e.A); }
        foreach (var l in adj) l.Sort();

        int start = rng.Below(n);
        var dist = Bfs(adj, start, -1);
        int boss = 0;
        for (int i = 1; i < n; i++) if (dist[i] > dist[boss]) boss = i;
        var reach = Bfs(adj, start, boss);
        var keyCand = new List<int>();
        for (int i = 0; i < n; i++) if (i != start && i != boss && reach[i] >= 0) keyCand.Add(i);
        int keyRoom = keyCand.Count > 0 ? keyCand[rng.Below(keyCand.Count)] : start;
        var tCand = new List<int>();
        for (int i = 0; i < n; i++) if (i != start && i != boss && i != keyRoom) tCand.Add(i);
        var dead = tCand.FindAll(i => adj[i].Count == 1);
        var pool = dead.Count > 0 ? dead : tCand;
        int treasure = pool.Count > 0 ? pool[rng.Below(pool.Count)] : -1;

        var tiles = new byte[o.W * o.H];
        foreach (var rm in rooms) Carver.Room(tiles, o.W, rm);
        var sorted = new List<(int A, int B, string Kind)>(final);
        sorted.Sort((x, y) =>
        {
            int cmp = x.A.CompareTo(y.A);
            if (cmp != 0) return cmp;
            cmp = x.B.CompareTo(y.B);
            return cmp != 0 ? cmp : string.CompareOrdinal(x.Kind, y.Kind);
        });
        foreach (var e in sorted) Carver.L(tiles, o.W, rooms[e.A].Cx, rooms[e.A].Cy, rooms[e.B].Cx, rooms[e.B].Cy, true);

        int lockedCount = 0;
        foreach (var e in final)
        {
            bool locked = e.A == boss || e.B == boss;
            if (locked) lockedCount++;
            r.Edges.Add(new Edge(e.A, e.B, e.Kind, locked));
        }
        for (int i = 0; i < n; i++)
        {
            var tags = new List<string>();
            if (i == start) tags.Add("start");
            if (i == boss) tags.Add("boss");
            if (i == keyRoom) tags.Add("key");
            if (i == treasure) tags.Add("treasure");
            r.Nodes.Add(new Seedworks.Core.Node(i, rooms[i].X, rooms[i].Y, rooms[i].W, rooms[i].H, 0, tags));
        }
        r.SetGrid(o.W, o.H, Result.Legend("wall", "floor"), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(tiles))));
        r.Marker("start", rooms[start].Cx, rooms[start].Cy);
        r.Marker("boss", rooms[boss].Cx, rooms[boss].Cy);
        r.Marker("key", rooms[keyRoom].Cx, rooms[keyRoom].Cy);
        if (treasure >= 0) r.Marker("treasure", rooms[treasure].Cx, rooms[treasure].Cy);
        int deadEnds = 0;
        foreach (var l in adj) if (l.Count == 1) deadEnds++;
        r.Stat("rooms", n);
        r.Stat("edges", final.Count);
        r.Stat("mst_edges", mstEdges);
        r.Stat("loops", loops);
        r.Stat("boss_distance", dist[boss]);
        r.Stat("dead_ends", deadEnds);
        r.Stat("locked_edges", lockedCount);
    }

    private static long Key(int a, int b) => ((long)a << 32) | (uint)b;

    private static long InCircle(long ax, long ay, long bx, long by, long cx, long cy, long dx, long dy)
    {
        long adx = ax - dx, ady = ay - dy, bdx = bx - dx, bdy = by - dy, cdx = cx - dx, cdy = cy - dy;
        return (((adx * adx) + (ady * ady)) * ((bdx * cdy) - (cdx * bdy)))
             - (((bdx * bdx) + (bdy * bdy)) * ((adx * cdy) - (cdx * ady)))
             + (((cdx * cdx) + (cdy * cdy)) * ((adx * bdy) - (bdx * ady)));
    }

    private static int[] Bfs(List<int>[] adj, int from, int blocked)
    {
        int n = adj.Length;
        var dist = new int[n];
        for (int i = 0; i < n; i++) dist[i] = -1;
        var q = new int[n];
        int qh = 0, qt = 0;
        dist[from] = 0; q[qt++] = from;
        while (qh < qt)
        {
            int c = q[qh++];
            foreach (int nb in adj[c])
            {
                if (nb == blocked || dist[nb] >= 0) continue;
                dist[nb] = dist[c] + 1; q[qt++] = nb;
            }
        }
        return dist;
    }

    private static int Find(int[] parent, int x)
    {
        while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
        return x;
    }
}
