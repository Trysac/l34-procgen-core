using System;
using System.Collections.Generic;
using Seedworks.Json;

namespace Seedworks.Core;

/// <summary>Directions in the fixed order N, E, S, W (spec §1.6).</summary>
internal static class Dir
{
    public static readonly int[] Dx = { 0, 1, 0, -1 };
    public static readonly int[] Dy = { -1, 0, 1, 0 };
    public static int Opposite(int d) => (d + 2) & 3;
    public static int Parse(string s) => s switch { "N" => 0, "E" => 1, "S" => 2, _ => 3 };
}

/// <summary>Layer encodings of spec §3.2.</summary>
internal static class Rle
{
    // Two passes (size, then fill) so the encoder allocates exactly one byte array.
    public static string U8(byte[] cells)
    {
        int n = cells.Length, chunks = 0;
        for (int i = 0; i < n;)
        {
            int j = i + 1;
            while (j < n && cells[j] == cells[i]) j++;
            chunks += ((j - i) + 254) / 255;
            i = j;
        }
        var bytes = new byte[chunks * 2];
        int o = 0;
        for (int i = 0; i < n;)
        {
            byte v = cells[i];
            int j = i + 1;
            while (j < n && cells[j] == v) j++;
            for (int run = j - i; run > 0; run -= 255)
            {
                bytes[o++] = (byte)(run > 255 ? 255 : run);
                bytes[o++] = v;
            }
            i = j;
        }
        return Convert.ToBase64String(bytes);
    }

    public static string U16(ushort[] cells)
    {
        int n = cells.Length, chunks = 0;
        for (int i = 0; i < n;)
        {
            int j = i + 1;
            while (j < n && cells[j] == cells[i]) j++;
            chunks += ((j - i) + 254) / 255;
            i = j;
        }
        var bytes = new byte[chunks * 3];
        int o = 0;
        for (int i = 0; i < n;)
        {
            ushort v = cells[i];
            int j = i + 1;
            while (j < n && cells[j] == v) j++;
            for (int run = j - i; run > 0; run -= 255)
            {
                bytes[o++] = (byte)(run > 255 ? 255 : run);
                bytes[o++] = (byte)(v & 0xFF);
                bytes[o++] = (byte)(v >> 8);
            }
            i = j;
        }
        return Convert.ToBase64String(bytes);
    }
}

/// <summary>Parameter validation with the error model of spec §2.2.</summary>
internal sealed class Params
{
    private readonly JsonValue _src;
    private readonly HashSet<string> _declared = new(StringComparer.Ordinal);
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);
    public List<(string Param, string Code)> Errors { get; }
    public JsonValue Normalized { get; } = JsonValue.NewObject();

    public Params(JsonValue src, List<(string, string)> errors)
    {
        _src = src;
        Errors = errors;
    }

    public void Error(string param, string code)
    {
        Errors.Add((param, code));
        _failed.Add(param);
    }

    public bool Ok(string param) => !_failed.Contains(param);

    /// <summary>Declares a parameter and returns its raw value (null when absent).</summary>
    public JsonValue? Raw(string name)
    {
        _declared.Add(name);
        return _src.Get(name);
    }

    public void Echo(string name, JsonValue v) => Normalized.Set(name, v);

    public int Int(string name, int def, int min, int max)
    {
        var v = Raw(name);
        int result = def;
        if (v is not null)
        {
            if (v.Kind != JsonKind.Int) { Error(name, "type"); }
            else if (v.Int < min || v.Int > max) { Error(name, "range"); }
            else result = (int)v.Int;
        }
        Echo(name, JsonValue.Of(result));
        return result;
    }

    public string Enum(string name, string def, params string[] options)
    {
        var v = Raw(name);
        string result = def;
        if (v is not null)
        {
            if (v.Kind != JsonKind.String) Error(name, "type");
            else if (Array.IndexOf(options, v.Str) < 0) Error(name, "invalid");
            else result = v.Str!;
        }
        Echo(name, JsonValue.Of(result));
        return result;
    }

    /// <summary>Reports every key that no generator parameter declared.</summary>
    public void CheckUnknown()
    {
        foreach (var kv in _src.Members!)
        {
            if (!_declared.Contains(kv.Key)) Error(kv.Key, "unknown");
        }
    }
}

/// <summary>An edge of the result graph.</summary>
internal readonly record struct Edge(int A, int B, string Kind, bool? Locked);

/// <summary>A node of the result graph.</summary>
internal sealed record Node(int Id, int X, int Y, int W, int H, int Floor, List<string> Tags);

/// <summary>A module placement (building.floorplan).</summary>
internal readonly record struct Placement(int Module, int X, int Y, int Floor, int Rot);

/// <summary>Builds a procgen-result.v1 object (spec §3.1).</summary>
internal sealed class Result
{
    public static readonly string[] ModuleNames = { "floor", "wall", "wall_window", "door", "corner", "stairs", "roof_flat", "roof_edge" };

    public string Status { get; set; } = "ok";
    public JsonValue? Grid { get; private set; }
    public List<Node> Nodes { get; } = new();
    public List<Edge> Edges { get; } = new();
    public List<Placement> Placements { get; } = new();
    public JsonValue Markers { get; } = JsonValue.NewArray();
    public JsonValue Stats { get; } = JsonValue.NewObject();

    public void SetGrid(int w, int h, JsonValue legend, JsonValue layers)
    {
        Grid = JsonValue.NewObject().Set("w", w).Set("h", h).Set("legend", legend).Set("layers", layers);
    }

    public static JsonValue Layer(string encoding, string data) => JsonValue.NewObject().Set("encoding", encoding).Set("data", data);

    public static JsonValue Legend(params string[] names)
    {
        var o = JsonValue.NewObject();
        for (int i = 0; i < names.Length; i++) o.Set(i.ToString(System.Globalization.CultureInfo.InvariantCulture), names[i]);
        return o;
    }

    public void Marker(string kind, int x, int y) => Markers.Add(JsonValue.NewObject().Set("kind", kind).Set("x", x).Set("y", y));

    public void Stat(string name, long v) => Stats.Set(name, v);

    public void Contradiction()
    {
        Status = "contradiction";
        Grid = null;
        Nodes.Clear(); Edges.Clear(); Placements.Clear();
        Markers.Items!.Clear();
    }

    public JsonValue ToJson(string generator, string seed, JsonValue normalized)
    {
        var nodes = JsonValue.NewArray();
        var sortedNodes = new List<Node>(Nodes);
        sortedNodes.Sort((a, b) => a.Id.CompareTo(b.Id));
        foreach (var n in sortedNodes)
        {
            var tags = new List<string>(n.Tags);
            tags.Sort(string.CompareOrdinal);
            var t = JsonValue.NewArray();
            foreach (var s in tags) t.Add(s);
            nodes.Add(JsonValue.NewObject().Set("id", n.Id).Set("x", n.X).Set("y", n.Y).Set("w", n.W).Set("h", n.H).Set("floor", n.Floor).Set("tags", t));
        }
        var edges = JsonValue.NewArray();
        var sortedEdges = new List<Edge>(Edges);
        sortedEdges.Sort((a, b) =>
        {
            int c = a.A.CompareTo(b.A);
            if (c != 0) return c;
            c = a.B.CompareTo(b.B);
            return c != 0 ? c : string.CompareOrdinal(a.Kind, b.Kind);
        });
        foreach (var e in sortedEdges)
        {
            var o = JsonValue.NewObject().Set("a", e.A).Set("b", e.B).Set("kind", e.Kind);
            if (e.Locked.HasValue) o.Set("locked", JsonValue.Of(e.Locked.Value));
            edges.Add(o);
        }
        var placements = JsonValue.NewArray();
        var sortedP = new List<Placement>(Placements);
        sortedP.Sort((a, b) =>
        {
            int c = a.Floor.CompareTo(b.Floor);
            if (c != 0) return c;
            c = a.Y.CompareTo(b.Y);
            if (c != 0) return c;
            c = a.X.CompareTo(b.X);
            if (c != 0) return c;
            c = a.Module.CompareTo(b.Module);
            return c != 0 ? c : a.Rot.CompareTo(b.Rot);
        });
        foreach (var p in sortedP)
        {
            // Keys inserted in canonical order so the writer does not need to sort them.
            placements.Add(JsonValue.NewObject().Set("floor", p.Floor).Set("module", ModuleNames[p.Module]).Set("rot", p.Rot).Set("x", p.X).Set("y", p.Y));
        }
        return JsonValue.NewObject()
            .Set("schema", "procgen-result.v1")
            .Set("spec_version", Procgen.SpecVersion)
            .Set("generator", generator)
            .Set("seed", seed)
            .Set("status", Status)
            .Set("params", normalized)
            .Set("grid", Grid ?? JsonValue.Null)
            .Set("graph", JsonValue.NewObject().Set("nodes", nodes).Set("edges", edges))
            .Set("placements", placements)
            .Set("markers", Markers)
            .Set("stats", Stats);
    }
}

/// <summary>A generator: validates its parameters, then runs on a stream.</summary>
internal abstract class Generator
{
    public abstract string Id { get; }
    public abstract object Parse(Params p);
    public abstract void Run(object options, Pcg32 rng, Result r);
}
