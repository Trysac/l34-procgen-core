using System;
using System.Globalization;
using System.Text;
using Seedworks.Json;

namespace Seedworks;

/// <summary>Typed entry points for the maze generators (thin facade over <see cref="Procgen"/>).</summary>
public static class Maze
{
    /// <summary>maze.backtracker</summary>
    public static GenResult Backtracker(int w, int h, ulong seed, int braid = 0) => Run("maze.backtracker", w, h, seed, braid);
    /// <summary>maze.prim</summary>
    public static GenResult Prim(int w, int h, ulong seed, int braid = 0) => Run("maze.prim", w, h, seed, braid);
    /// <summary>maze.kruskal</summary>
    public static GenResult Kruskal(int w, int h, ulong seed, int braid = 0) => Run("maze.kruskal", w, h, seed, braid);
    /// <summary>maze.wilson (uniform spanning tree)</summary>
    public static GenResult Wilson(int w, int h, ulong seed, int braid = 0) => Run("maze.wilson", w, h, seed, braid);
    /// <summary>maze.eller (memory O(w))</summary>
    public static GenResult Eller(int w, int h, ulong seed, int braid = 0) => Run("maze.eller", w, h, seed, braid);
    /// <summary>maze.growing_tree with the cell-selection mix in percent (must add up to 100).</summary>
    public static GenResult GrowingTree(int w, int h, ulong seed, int newest = 75, int random = 25, int oldest = 0, int braid = 0) =>
        Typed.Run("maze.growing_tree", seed, Typed.P(("w", w), ("h", h), ("braid", braid)).Set("mix",
            JsonValue.NewObject().Set("newest", newest).Set("random", random).Set("oldest", oldest)));

    private static GenResult Run(string id, int w, int h, ulong seed, int braid) => Typed.Run(id, seed, Typed.P(("w", w), ("h", h), ("braid", braid)));
}

/// <summary>Typed entry points for the map generators.</summary>
public static class Maps
{
    /// <summary>cave.cellular</summary>
    public static GenResult Cave(int w, int h, ulong seed, int fill = 45, int steps = 4, int birth = 5, int survive = 4, int minRegion = 1) =>
        Typed.Run("cave.cellular", seed, Typed.P(("w", w), ("h", h), ("fill", fill), ("steps", steps), ("birth", birth), ("survive", survive), ("min_region", minRegion)));

    /// <summary>terrain.fbm; <paramref name="bands"/> null = default biome thresholds.</summary>
    public static GenResult Terrain(int w, int h, ulong seed, int octaves = 5, int scale = 32, int[]? bands = null)
    {
        var p = Typed.P(("w", w), ("h", h), ("octaves", octaves), ("scale", scale));
        if (bands is not null)
        {
            var a = JsonValue.NewArray();
            foreach (int b in bands) a.Add(b);
            p.Set("bands", a);
        }
        return Typed.Run("terrain.fbm", seed, p);
    }

    /// <summary>path.td_route; <paramref name="goal"/> is N, E, S or W.</summary>
    public static GenResult TowerDefenseRoute(int w, int h, ulong seed, int spawns = 1, char goal = 'E', int minLen = 20, int maxLen = 200, int maxTurns = 12, int buildableRatio = 40) =>
        Typed.Run("path.td_route", seed, Typed.P(("w", w), ("h", h), ("spawns", spawns), ("min_len", minLen), ("max_len", maxLen), ("max_turns", maxTurns), ("buildable_ratio", buildableRatio))
            .Set("goal", goal.ToString(CultureInfo.InvariantCulture)));
}

/// <summary>Typed entry points for dungeons, WFC and buildings.</summary>
public static class Levels
{
    /// <summary>dungeon.bsp</summary>
    public static GenResult BspDungeon(int w, int h, ulong seed, int minRoom = 4, int maxDepth = 4, bool straightCorridors = false) =>
        Typed.Run("dungeon.bsp", seed, Typed.P(("w", w), ("h", h), ("min_room", minRoom), ("max_depth", maxDepth)).Set("corridor", straightCorridors ? "straight" : "L"));

    /// <summary>dungeon.graph (start, boss, key and treasure tags).</summary>
    public static GenResult GraphDungeon(int rooms, ulong seed, int w = 64, int h = 64, int minSize = 4, int maxSize = 8, int loopRatio = 15) =>
        Typed.Run("dungeon.graph", seed, Typed.P(("rooms", rooms), ("w", w), ("h", h), ("min_size", minSize), ("max_size", maxSize), ("loop_ratio", loopRatio)));

    /// <summary>wfc.tiled with a built-in tileset: paths, pipes or dungeon.</summary>
    public static GenResult Wfc(int w, int h, ulong seed, string tileset = "paths", int maxBacktracks = 200) =>
        Typed.Run("wfc.tiled", seed, Typed.P(("w", w), ("h", h), ("max_backtracks", maxBacktracks)).Set("tileset", tileset));

    /// <summary>building.floorplan with the default house program; <paramref name="entranceSide"/> is N, E, S or W.</summary>
    public static GenResult Floorplan(int w, int h, ulong seed, int floors = 2, char entranceSide = 'S') =>
        Typed.Run("building.floorplan", seed, Typed.P(("w", w), ("h", h), ("floors", floors)).Set("entrance_side", entranceSide.ToString(CultureInfo.InvariantCulture)));
}

/// <summary>Decodes result layers without a JSON library (for engines: Unity, servers).</summary>
public static class ResultLayers
{
    /// <summary>Returns (width, height, one value per cell in row-major order) of a grid layer, or null.</summary>
    public static (int W, int H, int[] Cells)? Decode(GenResult result, string layer = "tiles")
    {
        if (result is null) throw new ArgumentNullException(nameof(result));
        var root = JsonReader.Parse(Encoding.UTF8.GetBytes(result.Json));
        var grid = root.Get("grid");
        var l = grid?.Get("layers")?.Get(layer);
        if (grid is null || l is null) return null;
        int w = (int)grid.Get("w")!.Int, h = (int)grid.Get("h")!.Int;
        bool u16 = l.Get("encoding")!.Str == "u16le-rle-base64";
        byte[] bytes = Convert.FromBase64String(l.Get("data")!.Str!);
        var cells = new int[w * h];
        int k = 0, step = u16 ? 3 : 2;
        for (int i = 0; i + step - 1 < bytes.Length; i += step)
        {
            int v = u16 ? bytes[i + 1] | (bytes[i + 2] << 8) : bytes[i + 1];
            for (int c = 0; c < bytes[i] && k < cells.Length; c++) cells[k++] = v;
        }
        return (w, h, cells);
    }
}

internal static class Typed
{
    public static JsonValue P(params (string Key, int Value)[] items)
    {
        var o = JsonValue.NewObject();
        foreach (var (k, v) in items) o.Set(k, v);
        return o;
    }

    public static GenResult Run(string generator, ulong seed, JsonValue prms) =>
        Procgen.Generate(new GenRequest(generator, seed, Canonical.Serialize(prms)));
}
