using System;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

internal enum MazeAlgo { Backtracker, Prim, Kruskal, Wilson, Eller, GrowingTree }

/// <summary>The six maze generators of spec §4.</summary>
internal sealed class MazeGenerator : Generator
{
    private sealed record Opt(int W, int H, int Braid, int Newest, int Random, int Oldest);

    private readonly MazeAlgo _algo;
    public override string Id { get; }

    public MazeGenerator(string id, MazeAlgo algo) { Id = id; _algo = algo; }

    public override object Parse(Params p)
    {
        int w = OddInt(p, "w");
        int h = OddInt(p, "h");
        int braid = p.Int("braid", 0, 0, 100);
        int newest = 75, random = 25, oldest = 0;
        if (_algo == MazeAlgo.GrowingTree)
        {
            var raw = p.Raw("mix");
            if (raw is not null)
            {
                bool typeOk = raw.Kind == JsonKind.Object;
                int[] vals = { 0, 0, 0 };
                string[] keys = { "newest", "random", "oldest" };
                bool rangeOk = true;
                if (typeOk)
                {
                    foreach (var kv in raw.Members!)
                    {
                        int k = Array.IndexOf(keys, kv.Key);
                        if (k < 0 || kv.Value.Kind != JsonKind.Int) { typeOk = false; break; }
                        if (kv.Value.Int < 0 || kv.Value.Int > 100) rangeOk = false;
                        else vals[k] = (int)kv.Value.Int;
                    }
                }
                if (!typeOk) p.Error("mix", "type");
                else if (!rangeOk) p.Error("mix", "range");
                else if (vals[0] + vals[1] + vals[2] != 100) p.Error("mix", "sum");
                else { newest = vals[0]; random = vals[1]; oldest = vals[2]; }
            }
            p.Echo("mix", JsonValue.NewObject().Set("newest", newest).Set("random", random).Set("oldest", oldest));
        }
        return new Opt(w, h, braid, newest, random, oldest);
    }

    private static int OddInt(Params p, string name)
    {
        int v = p.Int(name, 31, 5, 1025);
        if (p.Ok(name) && (v & 1) == 0) { p.Error(name, "odd"); v = 31; p.Echo(name, JsonValue.Of(31)); }
        return v;
    }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        var m = new MazeGrid(o.W, o.H);
        switch (_algo)
        {
            case MazeAlgo.Backtracker: Backtracker(m, rng); break;
            case MazeAlgo.Prim: Prim(m, rng); break;
            case MazeAlgo.Kruskal: Kruskal(m, rng); break;
            case MazeAlgo.Wilson: Wilson(m, rng); break;
            case MazeAlgo.Eller: Eller(m, rng); break;
            case MazeAlgo.GrowingTree: GrowingTree(m, rng, o.Newest, o.Random); break;
        }
        int braided = Braid(m, rng, o.Braid);
        m.Emit(r, braided);
    }

    private static void Backtracker(MazeGrid m, Pcg32 rng)
    {
        int n = m.N;
        var visited = new bool[n];
        var stack = new int[n];
        int sp = 0;
        var dirs = new int[4];
        int start = rng.Below(n);
        visited[start] = true;
        stack[sp++] = start;
        while (sp > 0)
        {
            int c = stack[sp - 1];
            int cnt = 0;
            for (int d = 0; d < 4; d++)
            {
                int nb = m.Neighbor(c, d);
                if (nb >= 0 && !visited[nb]) dirs[cnt++] = d;
            }
            if (cnt == 0) { sp--; continue; }
            int dd = dirs[rng.Below(cnt)];
            int nx = m.Carve(c, dd);
            visited[nx] = true;
            stack[sp++] = nx;
        }
    }

    private static void Prim(MazeGrid m, Pcg32 rng)
    {
        int n = m.N;
        var inMaze = new bool[n];
        var inFrontier = new bool[n];
        var frontier = new int[n];
        int fl = 0;
        var dirs = new int[4];
        int start = rng.Below(n);
        inMaze[start] = true;
        for (int d = 0; d < 4; d++)
        {
            int nb = m.Neighbor(start, d);
            if (nb >= 0 && !inMaze[nb] && !inFrontier[nb]) { inFrontier[nb] = true; frontier[fl++] = nb; }
        }
        while (fl > 0)
        {
            int i = rng.Below(fl);
            int f = frontier[i];
            frontier[i] = frontier[fl - 1];
            fl--;
            inFrontier[f] = false;
            int cnt = 0;
            for (int d = 0; d < 4; d++)
            {
                int nb = m.Neighbor(f, d);
                if (nb >= 0 && inMaze[nb]) dirs[cnt++] = d;
            }
            m.Carve(f, dirs[rng.Below(cnt)]);
            inMaze[f] = true;
            for (int d = 0; d < 4; d++)
            {
                int nb = m.Neighbor(f, d);
                if (nb >= 0 && !inMaze[nb] && !inFrontier[nb]) { inFrontier[nb] = true; frontier[fl++] = nb; }
            }
        }
    }

    private static void Kruskal(MazeGrid m, Pcg32 rng)
    {
        int n = m.N;
        var edges = new int[2 * n];
        int ec = 0;
        for (int k = 0; k < n; k++)
        {
            int i = k % m.Cw, j = k / m.Cw;
            if (i + 1 < m.Cw) edges[ec++] = (k << 1) | 0; // E
            if (j + 1 < m.Ch) edges[ec++] = (k << 1) | 1; // S
        }
        rng.Shuffle(edges, ec);
        var parent = new int[n];
        for (int k = 0; k < n; k++) parent[k] = k;
        for (int e = 0; e < ec; e++)
        {
            int k = edges[e] >> 1;
            int d = (edges[e] & 1) == 0 ? 1 : 2;
            int nb = m.Neighbor(k, d);
            int ra = Find(parent, k), rb = Find(parent, nb);
            if (ra == rb) continue;
            parent[ra] = rb;
            m.Carve(k, d);
        }
    }

    private static int Find(int[] parent, int x)
    {
        while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
        return x;
    }

    private static void Wilson(MazeGrid m, Pcg32 rng)
    {
        int n = m.N;
        var inTree = new bool[n];
        var walk = new int[n];
        var dirs = new int[4];
        var nb = m.NeighborTable();
        inTree[rng.Below(n)] = true;
        for (int k = 0; k < n; k++)
        {
            if (inTree[k]) continue;
            int cur = k;
            while (!inTree[cur])
            {
                int cnt = 0, b = cur * 4;
                for (int d = 0; d < 4; d++) if (nb[b + d] >= 0) dirs[cnt++] = d;
                int dd = dirs[rng.Below(cnt)];
                walk[cur] = dd;
                cur = nb[b + dd];
            }
            cur = k;
            while (!inTree[cur])
            {
                inTree[cur] = true;
                cur = m.Carve(cur, walk[cur]);
            }
        }
    }

    private static void Eller(MazeGrid m, Pcg32 rng)
    {
        // Labels are relabelled by first occurrence at every row (so they stay <= 2*cw) and merges
        // use a union-find over labels: only the partition matters for the output (spec §4), so
        // this is draw-for-draw identical to the replace-all wording, without its O(w²) per row.
        int cw = m.Cw, ch = m.Ch;
        var set = new int[cw];
        var down = new bool[cw];
        int cap = (2 * cw) + 2;
        var map = new int[cap];
        var parent = new int[cap];
        var cnt = new int[cap];
        var hasDown = new bool[cap];
        var seen = new bool[cap];
        int next = 1;
        for (int j = 0; j < ch; j++)
        {
            for (int i = 0; i < cw; i++) if (set[i] == 0) set[i] = next++;
            Array.Clear(map, 0, cap);
            int used = 0;
            for (int i = 0; i < cw; i++)
            {
                if (map[set[i]] == 0) map[set[i]] = ++used;
                set[i] = map[set[i]];
            }
            next = used + 1;
            for (int l = 0; l < cap; l++) parent[l] = l;
            bool last = j == ch - 1;
            for (int i = 0; i < cw - 1; i++)
            {
                int a = Find(parent, set[i]), b = Find(parent, set[i + 1]);
                if (a == b) continue;
                if (last || rng.Bounded(2) == 0)
                {
                    m.Carve((j * cw) + i, 1);
                    parent[b] = a;
                }
            }
            for (int i = 0; i < cw; i++) set[i] = Find(parent, set[i]);
            if (last) break;
            Array.Clear(cnt, 0, cap);
            Array.Clear(hasDown, 0, cap);
            Array.Clear(seen, 0, cap);
            for (int i = 0; i < cw; i++)
            {
                down[i] = rng.Bounded(2) == 0;
                cnt[set[i]]++;
                if (down[i]) hasDown[set[i]] = true;
            }
            for (int i = 0; i < cw; i++)
            {
                int s = set[i];
                if (seen[s]) continue;
                seen[s] = true;
                if (hasDown[s]) continue;
                int pick = rng.Below(cnt[s]);
                for (int x = i; x < cw; x++)
                {
                    if (set[x] != s) continue;
                    if (pick == 0) { down[x] = true; break; }
                    pick--;
                }
            }
            for (int i = 0; i < cw; i++)
            {
                if (down[i]) m.Carve((j * cw) + i, 2);
                else set[i] = 0;
            }
        }
    }

    private static void GrowingTree(MazeGrid m, Pcg32 rng, int newest, int random)
    {
        int n = m.N;
        var visited = new bool[n];
        var slots = new int[n];
        var fen = new Fenwick(n);
        int used = 0, live = 0;
        var dirs = new int[4];
        int start = rng.Below(n);
        visited[start] = true;
        slots[used] = start; fen.Add(used, 1); used++; live++;
        while (live > 0)
        {
            uint r = rng.Bounded(100);
            int idx;
            if (r < (uint)newest) idx = live - 1;
            else if (r < (uint)(newest + random)) idx = rng.Below(live);
            else idx = 0;
            int slot = fen.FindKth(idx);
            int c = slots[slot];
            int cnt = 0;
            for (int d = 0; d < 4; d++)
            {
                int nb = m.Neighbor(c, d);
                if (nb >= 0 && !visited[nb]) dirs[cnt++] = d;
            }
            if (cnt == 0) { fen.Add(slot, -1); live--; continue; }
            int nx = m.Carve(c, dirs[rng.Below(cnt)]);
            visited[nx] = true;
            slots[used] = nx; fen.Add(used, 1); used++; live++;
        }
    }

    private static int Braid(MazeGrid m, Pcg32 rng, int braid)
    {
        int n = m.N;
        int dc = 0;
        var deadEnds = new int[n];
        for (int k = 0; k < n; k++) if (m.Open(k) == 1) deadEnds[dc++] = k;
        int braided = 0;
        var dirs = new int[4];
        for (int t = 0; t < dc; t++)
        {
            int c = deadEnds[t];
            if (m.Open(c) != 1) continue;
            if (rng.Bounded(100) >= (uint)braid) continue;
            int cnt = 0;
            for (int d = 0; d < 4; d++)
            {
                if (m.Neighbor(c, d) >= 0 && (m.Conn[c] & (1 << d)) == 0) dirs[cnt++] = d;
            }
            if (cnt == 0) continue;
            m.Carve(c, dirs[rng.Below(cnt)]);
            braided++;
        }
        return braided;
    }
}

/// <summary>Fenwick tree with k-th order statistic, for growing_tree.</summary>
internal sealed class Fenwick
{
    private readonly int[] _t;
    private readonly int _n;
    private readonly int _log;

    public Fenwick(int n)
    {
        _n = n;
        _t = new int[n + 1];
        int lg = 1;
        while ((1 << lg) <= n) lg++;
        _log = lg;
    }

    public void Add(int i, int delta)
    {
        for (int x = i + 1; x <= _n; x += x & -x) _t[x] += delta;
    }

    /// <summary>Slot of the k-th (0-based) live element.</summary>
    public int FindKth(int k)
    {
        int pos = 0;
        int rem = k + 1;
        for (int b = 1 << _log; b > 0; b >>= 1)
        {
            int nx = pos + b;
            if (nx <= _n && _t[nx] < rem) { pos = nx; rem -= _t[nx]; }
        }
        return pos; // 1-based pos+1 is the answer, so 0-based slot = pos
    }
}

/// <summary>Cell/tile bookkeeping shared by the maze generators.</summary>
internal sealed class MazeGrid
{
    public readonly int W, H, Cw, Ch, N;
    public readonly byte[] Tiles;
    public readonly byte[] Conn;
    public int Passages;

    public MazeGrid(int w, int h)
    {
        W = w; H = h; Cw = (w - 1) / 2; Ch = (h - 1) / 2; N = Cw * Ch;
        Tiles = new byte[w * h];
        Conn = new byte[N];
    }

    private int[]? _nb;

    /// <summary>Neighbour table (4 ints per cell), built once; -1 = outside.</summary>
    public int[] NeighborTable()
    {
        if (_nb is not null) return _nb;
        var t = new int[N * 4];
        for (int k = 0; k < N; k++)
            for (int d = 0; d < 4; d++) t[(k * 4) + d] = Neighbor(k, d);
        return _nb = t;
    }

    public int Neighbor(int k, int d)
    {
        int i = k % Cw, j = k / Cw;
        return d switch
        {
            0 => j > 0 ? k - Cw : -1,
            1 => i < Cw - 1 ? k + 1 : -1,
            2 => j < Ch - 1 ? k + Cw : -1,
            _ => i > 0 ? k - 1 : -1,
        };
    }

    public int TileOf(int k) => ((2 * (k / Cw)) + 1) * W + (2 * (k % Cw)) + 1;

    /// <summary>Carves the passage from cell k in direction d and returns the neighbour.</summary>
    public int Carve(int k, int d)
    {
        int nb = Neighbor(k, d);
        int t = TileOf(k);
        Tiles[t] = 1;
        Tiles[t + Dir.Dx[d] + (Dir.Dy[d] * W)] = 1;
        Tiles[TileOf(nb)] = 1;
        Conn[k] |= (byte)(1 << d);
        Conn[nb] |= (byte)(1 << Dir.Opposite(d));
        Passages++;
        return nb;
    }

    public int Open(int k)
    {
        int c = Conn[k];
        return (c & 1) + ((c >> 1) & 1) + ((c >> 2) & 1) + ((c >> 3) & 1);
    }

    private int[] Bfs(int from, int[] queue)
    {
        var dist = new int[N];
        for (int k = 0; k < N; k++) dist[k] = -1;
        int qh = 0, qt = 0;
        dist[from] = 0; queue[qt++] = from;
        while (qh < qt)
        {
            int c = queue[qh++];
            for (int d = 0; d < 4; d++)
            {
                if ((Conn[c] & (1 << d)) == 0) continue;
                int nb = Neighbor(c, d);
                if (dist[nb] < 0) { dist[nb] = dist[c] + 1; queue[qt++] = nb; }
            }
        }
        return dist;
    }

    private static int Farthest(int[] dist)
    {
        int best = 0;
        for (int k = 1; k < dist.Length; k++) if (dist[k] > dist[best]) best = k;
        return best;
    }

    public void Emit(Result r, int braided)
    {
        var queue = new int[N];
        int a = Farthest(Bfs(0, queue));
        var da = Bfs(a, queue);
        int b = Farthest(da);
        int dead = 0, junctions = 0, straights = 0, turns = 0;
        for (int k = 0; k < N; k++)
        {
            int o = Open(k);
            if (o == 1) dead++;
            else if (o >= 3) junctions++;
            else if (o == 2)
            {
                int c = Conn[k];
                if (c == 0b0101 || c == 0b1010) straights++; else turns++;
            }
        }
        r.SetGrid(W, H, Result.Legend("wall", "floor"), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(Tiles))));
        int ta = TileOf(a), tb = TileOf(b);
        r.Marker("start", ta % W, ta / W);
        r.Marker("goal", tb % W, tb / W);
        r.Stat("cells", N);
        r.Stat("passages", Passages);
        r.Stat("dead_ends", dead);
        r.Stat("junctions", junctions);
        r.Stat("straights", straights);
        r.Stat("turns", turns);
        r.Stat("longest_path", da[b]);
        r.Stat("braided", braided);
        r.Stat("river_pct", (long)straights * 100 / N);
    }
}
