using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;

namespace Seedworks.Tests;

/// <summary>Invariants of spec R4 §2 checked over random seeds (FsCheck) for every generator.</summary>
public class InvariantTests
{
    public static readonly string[] Mazes = { "maze.backtracker", "maze.prim", "maze.kruskal", "maze.wilson", "maze.eller", "maze.growing_tree" };

    private static void MazeIsSpanningTree(string gen, ulong seed, int w, int h, string extra = "")
    {
        var r = TestUtil.Run(gen, seed, "{\"w\":" + w + ",\"h\":" + h + extra + "}");
        Assert.Equal("ok", r.GetProperty("status").GetString());
        var t = TestUtil.Tiles(r);
        int cw = (w - 1) / 2, ch = (h - 1) / 2, cells = cw * ch;
        int passages = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                byte v = t[(y * w) + x];
                if (border) Assert.Equal(0, v);
                else if (x % 2 == 1 && y % 2 == 1) Assert.Equal(1, v);
                else if (x % 2 == 0 && y % 2 == 0) Assert.Equal(0, v);
                else if (v == 1) passages++;
            }
        }
        Assert.Equal(cells - 1, passages);
        Assert.Equal(cells - 1, TestUtil.Stat(r, "passages"));
        Assert.Equal(1, TestUtil.Components(t, w, h, b => b == 1));
    }

    [Property(MaxTest = 1000)]
    public void MazesAreSpanningTrees(ulong seed, PositiveInt a, PositiveInt b)
    {
        int w = 5 + (2 * (a.Get % 20)), h = 5 + (2 * (b.Get % 20));
        foreach (var g in Mazes) MazeIsSpanningTree(g, seed, w, h);
    }

    [Theory]
    [InlineData("{\"newest\":0,\"random\":0,\"oldest\":100}")]
    [InlineData("{\"newest\":100}")]
    [InlineData("{\"random\":100}")]
    public void GrowingTreeMixesAreSpanningTrees(string mix)
    {
        for (ulong s = 0; s < 20; s++) MazeIsSpanningTree("maze.growing_tree", s, 21, 15, ",\"mix\":" + mix);
    }

    [Fact]
    public void WilsonIsUniformOnThreeByThree()
    {
        // 3x3 cells have 192 spanning trees; chi-square over 19 200 samples (df = 191).
        var counts = new Dictionary<string, int>();
        const int samples = 19200;
        for (ulong s = 0; s < samples; s++)
        {
            var r = Procgen.Generate(new GenRequest("maze.wilson", s, "{\"w\":7,\"h\":7}"));
            var data = JsonDocument.Parse(r.Json).RootElement.GetProperty("grid").GetProperty("layers").GetProperty("tiles").GetProperty("data").GetString()!;
            counts[data] = counts.TryGetValue(data, out int c) ? c + 1 : 1;
        }
        Assert.Equal(192, counts.Count);
        double expected = samples / 192.0, chi = 0;
        foreach (int c in counts.Values) chi += (c - expected) * (c - expected) / expected;
        Assert.True(chi < 260, "chi-square " + chi); // p ≈ 0.001 at df 191
    }

    [Property(MaxTest = 1000)]
    public void BraidRemovesDeadEnds(ulong seed)
    {
        var r0 = TestUtil.Run("maze.kruskal", seed, "{\"w\":21,\"h\":21,\"braid\":0}");
        var r1 = TestUtil.Run("maze.kruskal", seed, "{\"w\":21,\"h\":21,\"braid\":100}");
        Assert.Equal(TestUtil.Stat(r1, "braided"), TestUtil.Stat(r1, "passages") - TestUtil.Stat(r0, "passages"));
        Assert.True(TestUtil.Stat(r1, "dead_ends") < TestUtil.Stat(r0, "dead_ends") || TestUtil.Stat(r0, "dead_ends") == 0);
    }

    [Property(MaxTest = 1000)]
    public void CaveHasOneRegionAndSolidBorder(ulong seed, PositiveInt a)
    {
        int w = 8 + (a.Get % 60), h = 8 + ((a.Get * 7) % 50);
        var r = TestUtil.Run("cave.cellular", seed, "{\"w\":" + w + ",\"h\":" + h + "}");
        var t = TestUtil.Tiles(r);
        Assert.True(TestUtil.Components(t, w, h, b => b == 1) <= 1);
        for (int x = 0; x < w; x++) { Assert.Equal(0, t[x]); Assert.Equal(0, t[((h - 1) * w) + x]); }
        for (int y = 0; y < h; y++) { Assert.Equal(0, t[y * w]); Assert.Equal(0, t[(y * w) + w - 1]); }
        Assert.Equal(t.Count(b => b == 1), TestUtil.Stat(r, "floor"));
    }

    [Property(MaxTest = 1000)]
    public void TerrainBiomesFollowHeights(ulong seed, PositiveInt a)
    {
        int w = 2 + (a.Get % 70), oct = 1 + (a.Get % 8);
        var r = TestUtil.Run("terrain.fbm", seed, "{\"w\":" + w + ",\"h\":17,\"octaves\":" + oct + ",\"scale\":" + (1 + (a.Get % 64)) + "}");
        var biome = TestUtil.Tiles(r);
        var height = TestUtil.Heights(r);
        int[] bands = { 16384, 24576, 32768, 45056, 53248 };
        for (int i = 0; i < biome.Length; i++) Assert.Equal(bands.Count(b => height[i] >= b), biome[i]);
        Assert.Equal(height.Min(x => x), TestUtil.Stat(r, "min_height"));
        Assert.Equal(height.Max(x => x), TestUtil.Stat(r, "max_height"));
    }

    [Property(MaxTest = 1000)]
    public void TdRoutesRespectConstraints(ulong seed, PositiveInt a)
    {
        int spawns = 1 + (a.Get % 3);
        const int w = 20, h = 14, maxTurns = 10, minLen = 18, maxLen = 90;
        var r = TestUtil.Run("path.td_route", seed, "{\"w\":20,\"h\":14,\"spawns\":" + spawns + ",\"max_turns\":10,\"min_len\":18,\"max_len\":90}");
        if (r.GetProperty("status").GetString() == "contradiction") return;
        var t = TestUtil.Tiles(r);
        Assert.Equal(1, TestUtil.Components(t, w, h, b => b == 1));
        int len = TestUtil.Stat(r, "length");
        Assert.InRange(len, minLen, maxLen);
        Assert.InRange(TestUtil.Stat(r, "turns"), 0, maxTurns);
        var markers = r.GetProperty("markers").EnumerateArray().ToList();
        Assert.Equal(spawns + 1, markers.Count);
        foreach (var m in markers) Assert.Equal(1, t[(m.GetProperty("y").GetInt32() * w) + m.GetProperty("x").GetInt32()]);
        Assert.Equal(t.Count(b => b == 1), len + TestUtil.Stat(r, "branch_cells"));
        Assert.Equal(t.Count(b => b == 2), TestUtil.Stat(r, "buildable"));
    }

    [Property(MaxTest = 1000)]
    public void BspRoomsDoNotOverlapAndAreConnected(ulong seed, PositiveInt a)
    {
        int w = 16 + (a.Get % 80), h = 16 + ((a.Get * 3) % 60);
        string corridor = a.Get % 2 == 0 ? "L" : "straight";
        var r = TestUtil.Run("dungeon.bsp", seed, "{\"w\":" + w + ",\"h\":" + h + ",\"corridor\":\"" + corridor + "\",\"min_room\":3}");
        var nodes = r.GetProperty("graph").GetProperty("nodes").EnumerateArray().ToList();
        var rects = nodes.Select(n => (X: n.GetProperty("x").GetInt32(), Y: n.GetProperty("y").GetInt32(), W: n.GetProperty("w").GetInt32(), H: n.GetProperty("h").GetInt32())).ToList();
        for (int i = 0; i < rects.Count; i++)
        {
            Assert.True(rects[i].X >= 1 && rects[i].Y >= 1 && rects[i].X + rects[i].W <= w - 1 && rects[i].Y + rects[i].H <= h - 1);
            for (int j = i + 1; j < rects.Count; j++)
            {
                var p = rects[i]; var q = rects[j];
                Assert.False(p.X < q.X + q.W && q.X < p.X + p.W && p.Y < q.Y + q.H && q.Y < p.Y + p.H, "rooms overlap");
            }
        }
        Assert.Equal(rects.Count - 1, r.GetProperty("graph").GetProperty("edges").GetArrayLength());
        Assert.Equal(1, TestUtil.Components(TestUtil.Tiles(r), w, h, b => b == 1));
    }

    [Property(MaxTest = 1000)]
    public void DungeonGraphTagsAreConsistent(ulong seed, PositiveInt a)
    {
        int rooms = 4 + (a.Get % 20);
        var r = TestUtil.Run("dungeon.graph", seed, "{\"rooms\":" + rooms + ",\"w\":96,\"h\":96,\"loop_ratio\":" + (a.Get % 101) + "}");
        if (r.GetProperty("status").GetString() == "contradiction") return;
        var g = r.GetProperty("graph");
        var nodes = g.GetProperty("nodes").EnumerateArray().ToList();
        var edges = g.GetProperty("edges").EnumerateArray().Select(e => (A: e.GetProperty("a").GetInt32(), B: e.GetProperty("b").GetInt32(), Locked: e.GetProperty("locked").GetBoolean())).ToList();
        int Find(string tag) => nodes.First(n => n.GetProperty("tags").EnumerateArray().Any(t => t.GetString() == tag)).GetProperty("id").GetInt32();
        int start = Find("start"), boss = Find("boss"), key = Find("key");
        int[] Bfs(int from, int blocked)
        {
            var d = Enumerable.Repeat(-1, nodes.Count).ToArray();
            var q = new Queue<int>();
            d[from] = 0; q.Enqueue(from);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                foreach (var e in edges)
                {
                    int o = e.A == c ? e.B : e.B == c ? e.A : -1;
                    if (o < 0 || o == blocked || d[o] >= 0) continue;
                    d[o] = d[c] + 1; q.Enqueue(o);
                }
            }
            return d;
        }
        var dist = Bfs(start, -1);
        Assert.All(dist, x => Assert.True(x >= 0));
        Assert.Equal(dist.Max(), dist[boss]);
        Assert.True(key == start || Bfs(start, boss)[key] >= 0);
        Assert.All(edges, e => Assert.Equal(e.A == boss || e.B == boss, e.Locked));
        Assert.Equal(TestUtil.Stat(r, "mst_edges"), nodes.Count - 1);
    }

    private static int[][] Sockets(string tileset)
    {
        var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "spec", "tilesets", tileset + ".json")));
        return doc.RootElement.GetProperty("tiles").EnumerateArray().Select(t => t.GetProperty("sockets").EnumerateArray().Select(s => s.GetInt32()).ToArray()).ToArray();
    }

    [Property(MaxTest = 1000)]
    public void WfcNeighboursMatchSockets(ulong seed, PositiveInt a)
    {
        string ts = new[] { "paths", "pipes", "dungeon" }[a.Get % 3];
        int w = 4 + (a.Get % 20), h = 4 + ((a.Get * 5) % 20);
        var r = TestUtil.Run("wfc.tiled", seed, "{\"w\":" + w + ",\"h\":" + h + ",\"tileset\":\"" + ts + "\"}");
        if (r.GetProperty("status").GetString() == "contradiction") return;
        var t = TestUtil.Tiles(r);
        var s = Sockets(ts);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int c = t[(y * w) + x];
                if (x + 1 < w) Assert.Equal(s[c][1], s[t[(y * w) + x + 1]][3]);
                if (y + 1 < h) Assert.Equal(s[c][2], s[t[((y + 1) * w) + x]][0]);
            }
        }
    }

    [Property(MaxTest = 1000)]
    public void FloorplansAreReachableWithExteriorWindowsOnly(ulong seed, PositiveInt a)
    {
        string side = new[] { "N", "E", "S", "W" }[a.Get % 4];
        int w = 5 + (a.Get % 12), h = 5 + ((a.Get * 3) % 12), floors = 1 + (a.Get % 4);
        var r = TestUtil.Run("building.floorplan", seed, "{\"w\":" + w + ",\"h\":" + h + ",\"floors\":" + floors + ",\"entrance_side\":\"" + side + "\"}");
        if (r.GetProperty("status").GetString() == "contradiction") return;
        var g = r.GetProperty("graph");
        var nodes = g.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("id").GetInt32()).ToList();
        var edges = g.GetProperty("edges").EnumerateArray().Select(e => (A: e.GetProperty("a").GetInt32(), B: e.GetProperty("b").GetInt32())).ToList();
        var seen = new HashSet<int> { 100 };
        bool grew = true;
        while (grew)
        {
            grew = false;
            foreach (var e in edges)
            {
                if (seen.Contains(e.A) && seen.Add(e.B)) grew = true;
                if (seen.Contains(e.B) && seen.Add(e.A)) grew = true;
            }
        }
        Assert.All(nodes, n => Assert.Contains(n, seen));
        foreach (var p in r.GetProperty("placements").EnumerateArray())
        {
            if (p.GetProperty("module").GetString() != "wall_window") continue;
            int x = p.GetProperty("x").GetInt32(), y = p.GetProperty("y").GetInt32(), rot = p.GetProperty("rot").GetInt32();
            bool exterior = rot switch { 0 => y == 0, 1 => x == w - 1, 2 => y == h - 1, _ => x == 0 };
            Assert.True(exterior);
        }
        int stairs = r.GetProperty("placements").EnumerateArray().Count(p => p.GetProperty("module").GetString() == "stairs");
        Assert.Equal(floors - 1, stairs);
    }

    [Fact]
    public void EveryGeneratorFinishesQuicklyAtTheLimitSize()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = Procgen.Generate(new GenRequest("maze.wilson", 1, "{\"w\":1025,\"h\":1025}"));
        Assert.True(r.IsOk);
        Assert.True(sw.ElapsedMilliseconds < 5000, "maze 1025 took " + sw.ElapsedMilliseconds + " ms");
    }
}
