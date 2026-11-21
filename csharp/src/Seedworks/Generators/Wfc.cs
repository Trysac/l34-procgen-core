using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

internal sealed record Tile(string Name, int Weight, int[] Sockets);

/// <summary>Tilesets: built-ins (embedded from spec/tilesets/*.json) and inline definitions.</summary>
internal static class Tilesets
{
    public static readonly string[] BuiltIn = { "paths", "pipes", "dungeon" };
    private static readonly Dictionary<string, List<Tile>> Cache = new(StringComparer.Ordinal);

    public static List<Tile> Get(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var t)) return t;
            using var s = typeof(Tilesets).Assembly.GetManifestResourceStream("tilesets." + name + ".json")
                ?? throw new InvalidOperationException("missing embedded tileset " + name);
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            var root = JsonReader.Parse(ms.ToArray());
            t = Parse(root.Get("tiles")!) ?? throw new InvalidOperationException("invalid embedded tileset " + name);
            Cache[name] = t;
            return t;
        }
    }

    /// <summary>Parses a "tiles" array; null when it violates spec §10.</summary>
    public static List<Tile>? Parse(JsonValue tiles)
    {
        if (tiles.Kind != JsonKind.Array || tiles.Items!.Count < 1 || tiles.Items.Count > 64) return null;
        var list = new List<Tile>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var t in tiles.Items)
        {
            if (t.Kind != JsonKind.Object || t.Members!.Count != 3) return null;
            var name = t.Get("name"); var weight = t.Get("weight"); var sockets = t.Get("sockets");
            if (name is null || weight is null || sockets is null) return null;
            if (name.Kind != JsonKind.String || !ValidName(name.Str!) || !names.Add(name.Str!)) return null;
            if (weight.Kind != JsonKind.Int || weight.Int < 1 || weight.Int > 1000) return null;
            if (sockets.Kind != JsonKind.Array || sockets.Items!.Count != 4) return null;
            var s = new int[4];
            for (int i = 0; i < 4; i++)
            {
                var v = sockets.Items[i];
                if (v.Kind != JsonKind.Int || v.Int < 0 || v.Int > 255) return null;
                s[i] = (int)v.Int;
            }
            list.Add(new Tile(name.Str!, (int)weight.Int, s));
        }
        return list;
    }

    private static bool ValidName(string s)
    {
        if (s.Length < 1 || s.Length > 32) return false;
        foreach (char c in s) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
        return true;
    }

    public static JsonValue ToJson(List<Tile> tiles)
    {
        var arr = JsonValue.NewArray();
        foreach (var t in tiles)
        {
            var s = JsonValue.NewArray();
            foreach (int v in t.Sockets) s.Add(v);
            arr.Add(JsonValue.NewObject().Set("name", t.Name).Set("weight", t.Weight).Set("sockets", s));
        }
        return JsonValue.NewObject().Set("tiles", arr);
    }
}

/// <summary>wfc.tiled (spec §10): simple-tiled WFC with a trail and bounded backtracking.</summary>
internal sealed class WfcTiled : Generator
{
    private sealed record Opt(int W, int H, List<Tile> Tiles, int MaxBacktracks);

    public override string Id => "wfc.tiled";

    public override object Parse(Params p)
    {
        int w = p.Int("w", 24, 2, 128), h = p.Int("h", 24, 2, 128);
        int mb = p.Int("max_backtracks", 200, 0, 100000);
        var raw = p.Raw("tileset");
        List<Tile> tiles = Tilesets.Get("paths");
        JsonValue echo = JsonValue.Of("paths");
        if (raw is not null)
        {
            if (raw.Kind != JsonKind.String && raw.Kind != JsonKind.Object)
            {
                p.Error("tileset", "type");
            }
            else if (raw.Kind == JsonKind.String && Array.IndexOf(Tilesets.BuiltIn, raw.Str) >= 0)
            {
                tiles = Tilesets.Get(raw.Str!);
                echo = raw;
            }
            else if (raw.Kind == JsonKind.Object && raw.Members!.Count == 1 && raw.Get("tiles") is { } arr && Tilesets.Parse(arr) is { } parsed)
            {
                tiles = parsed;
                echo = Tilesets.ToJson(parsed);
            }
            else p.Error("tileset", "invalid");
        }
        p.Echo("tileset", echo);
        return new Opt(w, h, tiles, mb);
    }

    internal static int PopCount(ulong x)
    {
#if NET
        return System.Numerics.BitOperations.PopCount(x);
#else
        x -= (x >> 1) & 0x5555555555555555UL;
        x = (x & 0x3333333333333333UL) + ((x >> 2) & 0x3333333333333333UL);
        x = (x + (x >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
        return (int)((x * 0x0101010101010101UL) >> 56);
#endif
    }

    private sealed class State
    {
        public int W, H, T;
        public ulong[] Dom = null!;
        public ulong[] Compat = null!; // [t*4+d]
        public List<(int Cell, ulong Old)> Trail = new();
        public int[] Stack = null!;
        public bool[] Queued = null!;
    }

    private static void SetDom(State s, int c, ulong v)
    {
        s.Trail.Add((c, s.Dom[c]));
        s.Dom[c] = v;
    }

    /// <summary>Arc consistency from the given cells; false on contradiction.</summary>
    private static bool Propagate(State s, IEnumerable<int> seeds)
    {
        int sp = 0;
        foreach (int c in seeds) { if (!s.Queued[c]) { s.Queued[c] = true; s.Stack[sp++] = c; } }
        bool ok = true;
        while (sp > 0)
        {
            int c = s.Stack[--sp];
            s.Queued[c] = false;
            if (!ok) continue;
            int x = c % s.W, y = c / s.W;
            ulong dom = s.Dom[c];
            for (int d = 0; d < 4 && ok; d++)
            {
                int nx = x + Dir.Dx[d], ny = y + Dir.Dy[d];
                if (nx < 0 || ny < 0 || nx >= s.W || ny >= s.H) continue;
                ulong allowed = 0;
                ulong m = dom;
                while (m != 0)
                {
                    int t = TrailingZero(m);
                    m &= m - 1;
                    allowed |= s.Compat[(t * 4) + d];
                }
                int nb = (ny * s.W) + nx;
                ulong nv = s.Dom[nb] & allowed;
                if (nv == s.Dom[nb]) continue;
                SetDom(s, nb, nv);
                if (nv == 0) { ok = false; break; }
                if (!s.Queued[nb]) { s.Queued[nb] = true; s.Stack[sp++] = nb; }
            }
        }
        return ok;
    }

    private static int TrailingZero(ulong m)
    {
#if NET
        return System.Numerics.BitOperations.TrailingZeroCount(m);
#else
        int n = 0;
        while ((m & 1UL) == 0) { m >>= 1; n++; }
        return n;
#endif
    }

    private static IEnumerable<int> One(int c) { yield return c; }

    private static IEnumerable<int> AllCells(int n) { for (int i = 0; i < n; i++) yield return i; }

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        int n = o.W * o.H, tc = o.Tiles.Count;
        var s = new State { W = o.W, H = o.H, T = tc, Dom = new ulong[n], Compat = new ulong[tc * 4], Stack = new int[n], Queued = new bool[n] };
        for (int t = 0; t < tc; t++)
        {
            for (int d = 0; d < 4; d++)
            {
                ulong mask = 0;
                for (int u = 0; u < tc; u++) if (o.Tiles[t].Sockets[d] == o.Tiles[u].Sockets[Dir.Opposite(d)]) mask |= 1UL << u;
                s.Compat[(t * 4) + d] = mask;
            }
        }
        var prio = new uint[n];
        for (int i = 0; i < n; i++) prio[i] = rng.NextU32();
        ulong full = tc == 64 ? ulong.MaxValue : (1UL << tc) - 1;
        for (int i = 0; i < n; i++) s.Dom[i] = full;
        int backtracks = 0, decisions = 0;
        var weights = new int[tc];
        var idx = new int[tc];
        var stack = new List<(int Cell, int Tile, int Pos)>();
        bool ok = Propagate(s, AllCells(n));
        if (!ok) { Fail(r, backtracks, decisions); return; }
        while (true)
        {
            int best = -1, bestCount = int.MaxValue;
            uint bestPrio = 0;
            for (int i = 0; i < n; i++)
            {
                int pc = PopCount(s.Dom[i]);
                if (pc <= 1) continue;
                if (pc < bestCount || (pc == bestCount && prio[i] < bestPrio))
                {
                    best = i; bestCount = pc; bestPrio = prio[i];
                }
            }
            if (best < 0) break;
            int k = 0;
            for (int t = 0; t < tc; t++) if ((s.Dom[best] & (1UL << t)) != 0) { idx[k] = t; weights[k] = o.Tiles[t].Weight; k++; }
            int tile = idx[rng.Weighted(weights, k)];
            decisions++;
            stack.Add((best, tile, s.Trail.Count));
            SetDom(s, best, 1UL << tile);
            ok = Propagate(s, One(best));
            while (!ok)
            {
                if (stack.Count == 0 || backtracks == o.MaxBacktracks) { Fail(r, backtracks, decisions); return; }
                backtracks++;
                var dec = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                for (int i = s.Trail.Count - 1; i >= dec.Pos; i--) s.Dom[s.Trail[i].Cell] = s.Trail[i].Old;
                s.Trail.RemoveRange(dec.Pos, s.Trail.Count - dec.Pos);
                ulong nv = s.Dom[dec.Cell] & ~(1UL << dec.Tile);
                SetDom(s, dec.Cell, nv);
                ok = nv != 0 && Propagate(s, One(dec.Cell));
            }
        }
        var tiles = new byte[n];
        var used = new bool[tc];
        for (int i = 0; i < n; i++)
        {
            int t = TrailingZero(s.Dom[i]);
            tiles[i] = (byte)t;
            used[t] = true;
        }
        int distinct = 0;
        foreach (bool u in used) if (u) distinct++;
        var names = new string[tc];
        for (int t = 0; t < tc; t++) names[t] = o.Tiles[t].Name;
        r.SetGrid(o.W, o.H, Result.Legend(names), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(tiles))));
        r.Stat("backtracks", backtracks);
        r.Stat("decisions", decisions);
        r.Stat("distinct_tiles", distinct);
    }

    private static void Fail(Result r, int backtracks, int decisions)
    {
        r.Contradiction();
        r.Stat("backtracks", backtracks);
        r.Stat("decisions", decisions);
    }

    internal static string Describe(List<Tile> tiles)
    {
        var sb = new StringBuilder();
        foreach (var t in tiles) sb.Append(t.Name).Append(' ');
        return sb.ToString();
    }
}
