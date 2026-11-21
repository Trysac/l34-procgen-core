using System;
using System.Collections.Generic;
using System.Text;
using Seedworks.Core;
using Seedworks.Generators;
using Seedworks.Json;

namespace Seedworks;

/// <summary>A generation request (procgen-request.v1).</summary>
/// <param name="Generator">Generator id, e.g. "maze.wilson".</param>
/// <param name="Seed">64-bit seed.</param>
/// <param name="Params">Parameters as a JSON object text, or null for the defaults.</param>
public sealed record GenRequest(string Generator, ulong Seed, string? Params = null)
{
    /// <summary>The request as JSON text.</summary>
    public string ToJson()
    {
        var sb = new StringBuilder();
        sb.Append("{\"schema\":\"procgen-request.v1\",\"generator\":");
        sb.Append(Canonical.Serialize(JsonValue.Of(Generator)));
        sb.Append(",\"seed\":\"").Append(Seed.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('"');
        if (Params is not null) sb.Append(",\"params\":").Append(Params);
        sb.Append('}');
        return sb.ToString();
    }
}

/// <summary>A generation result: its status and canonical JSON (procgen-result.v1).</summary>
public sealed record GenResult(string Status, string Json)
{
    private string? _hash;
    /// <summary>Lower-case hex SHA-256 of the canonical JSON.</summary>
    public string Hash => _hash ??= Canonical.Hash(Json);
    /// <summary>True when the status is "ok".</summary>
    public bool IsOk => Status == "ok";
}

/// <summary>Entry point of the library.</summary>
public static class Procgen
{
    /// <summary>Version of the algorithm specification implemented.</summary>
    public const string SpecVersion = "1.0.0";
    /// <summary>Maximum request size in bytes.</summary>
    public const int MaxRequestBytes = 65536;

    private static readonly Generator[] All =
    {
        new MazeGenerator("maze.backtracker", MazeAlgo.Backtracker),
        new MazeGenerator("maze.prim", MazeAlgo.Prim),
        new MazeGenerator("maze.kruskal", MazeAlgo.Kruskal),
        new MazeGenerator("maze.wilson", MazeAlgo.Wilson),
        new MazeGenerator("maze.eller", MazeAlgo.Eller),
        new MazeGenerator("maze.growing_tree", MazeAlgo.GrowingTree),
        new CaveCellular(),
        new TerrainFbm(),
        new TdRoute(),
        new DungeonBsp(),
        new DungeonGraph(),
        new WfcTiled(),
        new BuildingFloorplan(),
    };

    /// <summary>The 13 generator ids of spec 1.0.0.</summary>
    public static IReadOnlyList<string> GeneratorIds { get; } = Array.ConvertAll(All, g => g.Id);

    /// <summary>Runs a typed request.</summary>
    public static GenResult Generate(GenRequest request) => Generate(request.ToJson());

    /// <summary>Runs a request given as JSON text.</summary>
    /// <remarks>A string with a lone surrogate has no UTF-8 form and yields <c>$/json</c>.</remarks>
    public static GenResult Generate(string requestJson)
    {
        if (requestJson is null) throw new ArgumentNullException(nameof(requestJson));
        byte[] bytes;
        try { bytes = StrictUtf8.GetBytes(requestJson); }
        catch (EncoderFallbackException) { return Invalid(null, null, new() { ("$", "json") }); }
        return Generate(bytes);
    }

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    /// <summary>Runs a request given as UTF-8 bytes. Never throws for bad input (null is not input).</summary>
    public static GenResult Generate(byte[] request)
    {
        if (request is null) throw new ArgumentNullException(nameof(request));
        var errors = new List<(string, string)>();
        if (request.Length > MaxRequestBytes) return Invalid(null, null, new() { ("$", "too_large") });
        JsonValue root;
        try { root = JsonReader.Parse(request); }
        catch (JsonParseException e) { return Invalid(null, null, new() { ("$", e.Code) }); }
        if (root.Kind != JsonKind.Object) return Invalid(null, null, new() { ("$", "type") });

        string? generatorEcho = null;
        string? seedEcho = null;
        Generator? gen = null;
        ulong seed = 0;
        JsonValue? paramsObj = null;
        bool paramsValid = true;

        foreach (var kv in root.Members!)
        {
            if (kv.Key is not ("schema" or "generator" or "seed" or "params" or "algo_version")) errors.Add((kv.Key, "unknown"));
        }
        // Spec §12: the only algorithm generation of spec 1.x is "1"; the field is never echoed.
        var algo = root.Get("algo_version");
        if (algo is not null && !(algo.Kind == JsonKind.String && algo.Str == "1")) errors.Add(("algo_version", "invalid"));
        var schema = root.Get("schema");
        if (schema is null || schema.Kind != JsonKind.String || schema.Str != "procgen-request.v1") errors.Add(("schema", "invalid"));
        var g = root.Get("generator");
        if (g is not null && g.Kind == JsonKind.String)
        {
            generatorEcho = g.Str;
            gen = Array.Find(All, x => x.Id == g.Str);
        }
        if (gen is null) errors.Add(("generator", "unknown"));
        var s = root.Get("seed");
        if (s is not null && s.Kind == JsonKind.String && TryParseSeed(s.Str!, out seed)) seedEcho = s.Str;
        else errors.Add(("seed", "invalid"));
        var p = root.Get("params");
        if (p is null) paramsObj = JsonValue.NewObject();
        else if (p.Kind == JsonKind.Object) paramsObj = p;
        else { errors.Add(("params", "type")); paramsValid = false; }

        object? options = null;
        Params? ps = null;
        if (gen is not null && paramsValid)
        {
            ps = new Params(paramsObj!, errors);
            options = gen.Parse(ps);
            ps.CheckUnknown();
        }
        if (errors.Count > 0) return Invalid(generatorEcho, seedEcho, errors);

        var rng = Pcg32.ForGenerator(seed, gen!.Id);
        var r = new Result();
        gen.Run(options!, rng, r);
        string json = Canonical.Serialize(r.ToJson(gen.Id, seedEcho!, ps!.Normalized));
        return new GenResult(r.Status, json);
    }

    /// <summary>Parses a canonical decimal u64 seed (spec §2.2).</summary>
    public static bool TryParseSeed(string text, out ulong seed)
    {
        seed = 0;
        if (text.Length == 0 || text.Length > 20) return false;
        if (text.Length > 1 && text[0] == '0') return false;
        foreach (char c in text)
        {
            if (c < '0' || c > '9') return false;
            ulong d = (ulong)(c - '0');
            if (seed > (ulong.MaxValue - d) / 10) return false;
            seed = (seed * 10) + d;
        }
        return true;
    }

    /// <summary>Byte order of the UTF-8 encodings (spec §2.2); differs from UTF-16 ordinal
    /// order for characters above U+FFFF vs U+E000–U+FFFF.</summary>
    internal static int Utf8Compare(string a, string b)
    {
        byte[] x = Encoding.UTF8.GetBytes(a), y = Encoding.UTF8.GetBytes(b);
        int n = Math.Min(x.Length, y.Length);
        for (int i = 0; i < n; i++)
        {
            if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
        }
        return x.Length.CompareTo(y.Length);
    }

    private static GenResult Invalid(string? generator, string? seed, List<(string Param, string Code)> errors)
    {
        var sorted = new List<(string Param, string Code)>(errors);
        sorted.Sort((a, b) =>
        {
            int c = Utf8Compare(a.Param, b.Param);
            return c != 0 ? c : Utf8Compare(a.Code, b.Code);
        });
        var arr = JsonValue.NewArray();
        (string, string)? last = null;
        foreach (var e in sorted)
        {
            if (last.HasValue && last.Value.Item1 == e.Param && last.Value.Item2 == e.Code) continue;
            arr.Add(JsonValue.NewObject().Set("param", e.Param).Set("code", e.Code));
            last = e;
        }
        var o = JsonValue.NewObject()
            .Set("schema", "procgen-result.v1")
            .Set("spec_version", SpecVersion)
            .Set("generator", generator is null ? JsonValue.Null : JsonValue.Of(generator))
            .Set("seed", seed is null ? JsonValue.Null : JsonValue.Of(seed))
            .Set("status", "invalid_params")
            .Set("errors", arr);
        return new GenResult("invalid_params", Canonical.Serialize(o));
    }
}
