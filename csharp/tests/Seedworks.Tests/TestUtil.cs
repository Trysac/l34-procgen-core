using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Seedworks;

namespace Seedworks.Tests;

internal static class TestUtil
{
    public static string RepoRoot
    {
        get
        {
            var d = new DirectoryInfo(AppContext.BaseDirectory);
            while (d is not null && !File.Exists(Path.Combine(d.FullName, "spec", "ALGORITHMS.md"))) d = d.Parent;
            return d?.FullName ?? throw new InvalidOperationException("repo root not found");
        }
    }

    public static string Req(string generator, ulong seed, string? prms = null) =>
        new GenRequest(generator, seed, prms).ToJson();

    public static JsonElement Run(string generator, ulong seed, string? prms = null)
    {
        var r = Procgen.Generate(new GenRequest(generator, seed, prms));
        return JsonDocument.Parse(r.Json).RootElement.Clone();
    }

    public static byte[] Tiles(JsonElement result, string layer = "tiles")
    {
        var g = result.GetProperty("grid");
        int n = g.GetProperty("w").GetInt32() * g.GetProperty("h").GetInt32();
        var l = g.GetProperty("layers").GetProperty(layer);
        Assert.Equal("u8-rle-base64", l.GetProperty("encoding").GetString());
        var bytes = Convert.FromBase64String(l.GetProperty("data").GetString()!);
        var cells = new List<byte>(n);
        for (int i = 0; i + 1 < bytes.Length; i += 2)
        {
            Assert.InRange(bytes[i], 1, 255);
            for (int c = 0; c < bytes[i]; c++) cells.Add(bytes[i + 1]);
        }
        Assert.Equal(n, cells.Count);
        return cells.ToArray();
    }

    public static ushort[] Heights(JsonElement result)
    {
        var g = result.GetProperty("grid");
        int n = g.GetProperty("w").GetInt32() * g.GetProperty("h").GetInt32();
        var bytes = Convert.FromBase64String(g.GetProperty("layers").GetProperty("height").GetProperty("data").GetString()!);
        var cells = new List<ushort>(n);
        for (int i = 0; i + 2 < bytes.Length; i += 3)
            for (int c = 0; c < bytes[i]; c++) cells.Add((ushort)(bytes[i + 1] | (bytes[i + 2] << 8)));
        Assert.Equal(n, cells.Count);
        return cells.ToArray();
    }

    public static (int W, int H) Size(JsonElement r) => (r.GetProperty("grid").GetProperty("w").GetInt32(), r.GetProperty("grid").GetProperty("h").GetInt32());

    public static int Stat(JsonElement r, string name) => r.GetProperty("stats").GetProperty(name).GetInt32();

    /// <summary>Number of 4-connected components of cells where pred is true.</summary>
    public static int Components(byte[] t, int w, int h, Func<byte, bool> pred)
    {
        var seen = new bool[t.Length];
        int comps = 0;
        var q = new Queue<int>();
        for (int i = 0; i < t.Length; i++)
        {
            if (!pred(t[i]) || seen[i]) continue;
            comps++;
            seen[i] = true; q.Enqueue(i);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                int x = c % w, y = c / w;
                foreach (var (dx, dy) in new[] { (0, -1), (1, 0), (0, 1), (-1, 0) })
                {
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int ni = (ny * w) + nx;
                    if (!seen[ni] && pred(t[ni])) { seen[ni] = true; q.Enqueue(ni); }
                }
            }
        }
        return comps;
    }
}
