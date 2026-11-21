using System;
using System.Globalization;
using Seedworks.Core;
using Seedworks.Json;

namespace Seedworks.Generators;

/// <summary>cave.cellular (spec §5).</summary>
internal sealed class CaveCellular : Generator
{
    private sealed record Opt(int W, int H, int Fill, int Steps, int Birth, int Survive, int MinRegion);

    public override string Id => "cave.cellular";

    public override object Parse(Params p) => new Opt(
        p.Int("w", 64, 8, 1025), p.Int("h", 48, 8, 1025), p.Int("fill", 45, 0, 100), p.Int("steps", 4, 0, 16),
        p.Int("birth", 5, 0, 8), p.Int("survive", 4, 0, 8), p.Int("min_region", 1, 0, 1050625));

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        int w = o.W, h = o.H, n = w * h;
        var cur = new byte[n];
        var nxt = new byte[n];
        var label = new int[n];
        var queue = new int[n];
        int attempt = 0, largest = 0, removed = 0;
        while (true)
        {
            attempt++;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    cur[(y * w) + x] = border ? (byte)0 : (rng.Bounded(100) < (uint)o.Fill ? (byte)0 : (byte)1);
                }
            }
            for (int s = 0; s < o.Steps; s++)
            {
                Array.Copy(cur, nxt, n);
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        int walls = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                if (cur[((y + dy) * w) + x + dx] == 0) walls++;
                            }
                        }
                        int i = (y * w) + x;
                        nxt[i] = cur[i] == 0 ? (walls >= o.Survive ? (byte)0 : (byte)1) : (walls >= o.Birth ? (byte)0 : (byte)1);
                    }
                }
                (cur, nxt) = (nxt, cur);
            }
            // Label 4-connected floor regions in index order.
            Array.Clear(label, 0, n);
            int regions = 0, bestLabel = 0;
            largest = 0;
            for (int i = 0; i < n; i++)
            {
                if (cur[i] != 1 || label[i] != 0) continue;
                regions++;
                int qh = 0, qt = 0, size = 0;
                label[i] = regions; queue[qt++] = i;
                while (qh < qt)
                {
                    int c = queue[qh++];
                    size++;
                    int cx = c % w, cy = c / w;
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = cx + Dir.Dx[d], ny = cy + Dir.Dy[d];
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int ni = (ny * w) + nx;
                        if (cur[ni] == 1 && label[ni] == 0) { label[ni] = regions; queue[qt++] = ni; }
                    }
                }
                if (size > largest) { largest = size; bestLabel = regions; }
            }
            for (int i = 0; i < n; i++) if (cur[i] == 1 && label[i] != bestLabel) cur[i] = 0;
            removed = regions > 0 ? regions - 1 : 0;
            if (largest >= o.MinRegion || attempt == 8) break;
        }
        r.SetGrid(w, h, Result.Legend("wall", "floor"), JsonValue.NewObject().Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(cur))));
        for (int i = 0; i < n; i++)
        {
            if (cur[i] == 1) { r.Marker("start", i % w, i / w); break; }
        }
        r.Stat("floor", largest);
        r.Stat("regions_removed", removed);
        r.Stat("largest_region", largest);
        r.Stat("attempts", attempt);
        r.Stat("min_region_met", largest >= o.MinRegion ? 1 : 0);
    }
}

/// <summary>terrain.fbm (spec §6), integer value noise.</summary>
internal sealed class TerrainFbm : Generator
{
    private static readonly int[] DefaultBands = { 16384, 24576, 32768, 45056, 53248 };
    private static readonly string[] DefaultNames = { "deep_water", "water", "beach", "grass", "forest", "mountain" };

    private sealed record Opt(int W, int H, int Octaves, int Scale, int[] Bands, bool DefaultLegend);

    public override string Id => "terrain.fbm";

    public override object Parse(Params p)
    {
        int w = p.Int("w", 128, 2, 1025), h = p.Int("h", 128, 2, 1025);
        int oct = p.Int("octaves", 5, 1, 8), scale = p.Int("scale", 32, 1, 1024);
        int[] bands = DefaultBands;
        var raw = p.Raw("bands");
        if (raw is not null)
        {
            if (raw.Kind != JsonKind.Array || !raw.Items!.TrueForAll(v => v.Kind == JsonKind.Int)) p.Error("bands", "type");
            else if (raw.Items.Count < 1 || raw.Items.Count > 15 || !raw.Items.TrueForAll(v => v.Int >= 0 && v.Int <= 65535)) p.Error("bands", "range");
            else
            {
                var b = raw.Items.ConvertAll(v => (int)v.Int).ToArray();
                bool asc = true;
                for (int i = 1; i < b.Length; i++) if (b[i] <= b[i - 1]) asc = false;
                if (!asc) p.Error("bands", "order"); else bands = b;
            }
        }
        var echo = JsonValue.NewArray();
        foreach (int b in bands) echo.Add(b);
        p.Echo("bands", echo);
        bool def = bands.Length == DefaultBands.Length;
        for (int i = 0; def && i < bands.Length; i++) def = bands[i] == DefaultBands[i];
        return new Opt(w, h, oct, scale, bands, def);
    }

    private static uint Lattice(uint ix, uint iy, uint s)
    {
        uint k = (ix * 0x8DA6B343u) ^ (iy * 0xD8163841u) ^ (s * 0xCB1AB31Fu);
        k ^= k >> 16; k *= 0x7FEB352Du; k ^= k >> 15; k *= 0x846CA68Bu; k ^= k >> 16;
        return k >> 16;
    }

    private static ulong Fade(ulong t) => (t * t * (196608UL - (2UL * t))) >> 32;

    private static ulong Lerp(ulong a, ulong b, ulong s) => ((a * (65536UL - s)) + (b * s)) >> 16;

    public override void Run(object options, Pcg32 rng, Result r)
    {
        var o = (Opt)options;
        int w = o.W, h = o.H, n = w * h;
        var seeds = new uint[o.Octaves];
        for (int i = 0; i < o.Octaves; i++) seeds[i] = rng.NextU32();
        var height = new ushort[n];
        var biome = new byte[n];
        ulong denom = (1UL << o.Octaves) - 1;
        var counts = new long[o.Bands.Length + 1];
        int minH = 65535, maxH = 0;
        long sum = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                ulong acc = 0;
                for (int oc = 0; oc < o.Octaves; oc++)
                {
                    int cs = Math.Max(1, o.Scale >> oc);
                    int ix = x / cs, iy = y / cs;
                    ulong sx = Fade((ulong)((x - (ix * cs)) << 16) / (ulong)cs);
                    ulong sy = Fade((ulong)((y - (iy * cs)) << 16) / (ulong)cs);
                    uint s = seeds[oc];
                    ulong v00 = Lattice((uint)ix, (uint)iy, s), v10 = Lattice((uint)ix + 1, (uint)iy, s);
                    ulong v01 = Lattice((uint)ix, (uint)iy + 1, s), v11 = Lattice((uint)ix + 1, (uint)iy + 1, s);
                    ulong nv = Lerp(Lerp(v00, v10, sx), Lerp(v01, v11, sx), sy);
                    acc += nv << (o.Octaves - 1 - oc);
                }
                int hv = (int)(acc / denom);
                int bi = 0;
                foreach (int b in o.Bands) if (hv >= b) bi++;
                int idx = (y * w) + x;
                height[idx] = (ushort)hv;
                biome[idx] = (byte)bi;
                counts[bi]++;
                if (hv < minH) minH = hv;
                if (hv > maxH) maxH = hv;
                sum += hv;
            }
        }
        string[] names = new string[o.Bands.Length + 1];
        for (int i = 0; i < names.Length; i++) names[i] = o.DefaultLegend ? DefaultNames[i] : "biome_" + i.ToString(CultureInfo.InvariantCulture);
        r.SetGrid(w, h, Result.Legend(names), JsonValue.NewObject()
            .Set("tiles", Result.Layer("u8-rle-base64", Rle.U8(biome)))
            .Set("height", Result.Layer("u16le-rle-base64", Rle.U16(height))));
        r.Stat("min_height", minH);
        r.Stat("max_height", maxH);
        r.Stat("mean_height", sum / n);
        for (int i = 0; i < counts.Length; i++) r.Stat("biome_" + i.ToString(CultureInfo.InvariantCulture), counts[i]);
    }
}
