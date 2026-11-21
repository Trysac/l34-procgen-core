using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Seedworks;
using Seedworks.Json;

namespace Seedworks.Cli;

/// <summary>pgk: the common CLI of spec §4 (same help text and exit codes as the C++ one).</summary>
public static class Program
{
    private const string Version = "pgk 1.0.0 (csharp, spec 1.0.0)";

    public static int Main(string[] args)
    {
        // Byte-identical stdout across implementations: UTF-8 without BOM, LF newlines.
        Console.OutputEncoding = new UTF8Encoding(false);
        Console.Out.NewLine = "\n";
        Console.Error.NewLine = "\n";
        try
        {
            return Run(args, Console.Out, Console.Error);
        }
        catch (IOException e)
        {
            Console.Error.WriteLine("error: " + e.Message);
            return 1;
        }
        catch (UnauthorizedAccessException e)
        {
            Console.Error.WriteLine("error: " + e.Message);
            return 1;
        }
    }

    public static int Run(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h" or "help") { stdout.Write(Help()); return args.Length == 0 ? 2 : 0; }
        if (args[0] == "--version") { stdout.WriteLine(Version); return 0; }
        var rest = args.Skip(1).ToArray();
        switch (args[0])
        {
            case "gen": return Gen(rest, stdout, stderr);
            case "hash": return Hash(rest, stdout, stderr);
            case "check": return Check(rest, stdout, stderr);
            case "hashes": return Hashes(rest, stdout, stderr);
            case "render": return Render(rest, stdout, stderr);
            case "bench": return Bench(rest, stdout, stderr);
            case "list": foreach (var id in Procgen.GeneratorIds) stdout.WriteLine(id); return 0;
            default: stderr.WriteLine("error: unknown command '" + args[0] + "'"); stderr.Write(Help()); return 2;
        }
    }

    private static string Help()
    {
        using var s = typeof(Program).Assembly.GetManifestResourceStream("cli-help.txt")!;
        using var r = new StreamReader(s, Encoding.UTF8);
        return r.ReadToEnd().Replace("\r\n", "\n");
    }

    private static int Usage(TextWriter stderr, string msg)
    {
        stderr.WriteLine("error: " + msg);
        return 2;
    }

    private static int Gen(string[] a, TextWriter stdout, TextWriter stderr)
    {
        string? output = null, file = null, generator = null, seed = null;
        var prms = new List<(string, string)>();
        for (int i = 0; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "-o": if (++i >= a.Length) return Usage(stderr, "-o needs a path"); output = a[i]; break;
                case "--generator": if (++i >= a.Length) return Usage(stderr, "--generator needs an id"); generator = a[i]; break;
                case "--seed": if (++i >= a.Length) return Usage(stderr, "--seed needs a value"); seed = a[i]; break;
                case "--param":
                    if (++i >= a.Length) return Usage(stderr, "--param needs key=value");
                    int eq = a[i].IndexOf('=');
                    if (eq <= 0) return Usage(stderr, "--param needs key=value");
                    prms.Add((a[i].Substring(0, eq), a[i].Substring(eq + 1)));
                    break;
                default:
                    if (a[i].StartsWith('-') || file is not null) return Usage(stderr, "unexpected argument '" + a[i] + "'");
                    file = a[i];
                    break;
            }
        }
        byte[] request;
        if (file is not null)
        {
            if (generator is not null || seed is not null || prms.Count > 0) return Usage(stderr, "use either a request file or --generator/--seed/--param");
            request = File.ReadAllBytes(file);
        }
        else
        {
            if (generator is null || seed is null) return Usage(stderr, "gen needs <request.json> or --generator and --seed");
            var p = JsonValue.NewObject();
            foreach (var (k, v) in prms) p.Set(k, ParseParam(v));
            var req = JsonValue.NewObject().Set("schema", "procgen-request.v1").Set("generator", generator).Set("seed", seed).Set("params", p);
            request = Encoding.UTF8.GetBytes(Canonical.Serialize(req));
        }
        var res = Procgen.Generate(request);
        if (output is null) stdout.WriteLine(res.Json);
        else File.WriteAllText(output, res.Json + "\n", new UTF8Encoding(false));
        return res.Status switch { "ok" => 0, "contradiction" => 3, _ => 4 };
    }

    internal static JsonValue ParseParam(string v)
    {
        try
        {
            var parsed = JsonReader.Parse(Encoding.UTF8.GetBytes(v));
            return HasNonInteger(parsed) ? JsonValue.Of(v) : parsed;
        }
        catch (JsonParseException) { return JsonValue.Of(v); }
    }

    private static bool HasNonInteger(JsonValue v) => v.Kind switch
    {
        JsonKind.NonInt => true,
        JsonKind.Array => v.Items!.Exists(HasNonInteger),
        JsonKind.Object => v.Members!.Exists(m => HasNonInteger(m.Value)),
        _ => false,
    };

    private static int Hash(string[] a, TextWriter stdout, TextWriter stderr)
    {
        if (a.Length != 1) return Usage(stderr, "hash needs exactly one file");
        try
        {
            if (new FileInfo(a[0]).Length > (16L << 20)) { stderr.WriteLine("error: " + a[0] + " is larger than 16 MB"); return 1; }
            var v = JsonReader.Parse(File.ReadAllBytes(a[0]));
            stdout.WriteLine(Canonical.Hash(Canonical.Serialize(v)));
            return 0;
        }
        catch (Exception e) when (e is JsonParseException or FormatException)
        {
            stderr.WriteLine("error: cannot hash " + a[0] + ": " + e.Message);
            return 1;
        }
    }

    private static int Check(string[] a, TextWriter stdout, TextWriter stderr)
    {
        if (a.Length != 1) return Usage(stderr, "check needs a fixtures directory");
        string index = Path.Combine(a[0], "golden.jsonl");
        if (!File.Exists(index)) { stderr.WriteLine("error: " + index + " not found"); return 1; }
        int pass = 0, fail = 0;
        foreach (var line in File.ReadAllLines(index))
        {
            if (line.Trim().Length == 0) continue;
            JsonValue c;
            try { c = JsonReader.Parse(Encoding.UTF8.GetBytes(line)); }
            catch (JsonParseException) { fail++; stderr.WriteLine("FAIL malformed line: " + line); continue; }
            var idv = c.Get("id"); var hv = c.Get("hash"); var rv = c.Get("request");
            if (idv?.Str is null || hv?.Str is null || rv is null) { fail++; stderr.WriteLine("FAIL malformed case: " + line); continue; }
            string id = idv.Str, expected = hv.Str;
            string canonical;
            try { canonical = Canonical.Serialize(rv); }
            catch (FormatException) { fail++; stderr.WriteLine("FAIL non-canonical request in " + id); continue; }
            var res = Procgen.Generate(canonical);
            if (res.Hash == expected) pass++;
            else { fail++; stderr.WriteLine("FAIL " + id + " expected " + expected + " got " + res.Hash); }
        }
        stdout.WriteLine($"golden: {pass}/{pass + fail} passed");
        return fail == 0 ? 0 : 1;
    }

    private static int Hashes(string[] a, TextWriter stdout, TextWriter stderr)
    {
        if (a.Length != 1) return Usage(stderr, "hashes needs a requests file");
        byte[] all = File.ReadAllBytes(a[0]);
        var sb = new StringBuilder();
        int start = 0;
        for (int i = 0; i <= all.Length; i++)
        {
            if (i < all.Length && all[i] != (byte)'\n') continue;
            int end = i;
            if (end > start && all[end - 1] == (byte)'\r') end--;
            if (end > start)
            {
                var line = new byte[end - start];
                Array.Copy(all, start, line, 0, line.Length);
                var r = Procgen.Generate(line);
                sb.Append(r.Hash).Append(' ').Append(r.Status).Append('\n');
            }
            start = i + 1;
        }
        stdout.Write(sb.ToString());
        return 0;
    }

    private static int Bench(string[] a, TextWriter stdout, TextWriter stderr)
    {
        string? generator = null; int size = 257, iterations = 0;
        for (int i = 0; i < a.Length; i++)
        {
            switch (a[i])
            {
                case "--generator": if (++i >= a.Length) return Usage(stderr, "--generator needs an id"); generator = a[i]; break;
                case "--size": if (++i >= a.Length || !int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out size)) return Usage(stderr, "--size needs an integer"); break;
                case "--iterations": if (++i >= a.Length || !int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out iterations)) return Usage(stderr, "--iterations needs an integer"); break;
                default: return Usage(stderr, "unexpected argument '" + a[i] + "'");
            }
        }
        if (generator is null) return Usage(stderr, "bench needs --generator");
        string req = BenchRequest(generator, size, 42, out int w, out int h);
        if (iterations <= 0) iterations = (long)w * h > 100000 ? 7 : 31;
        Procgen.Generate(req); // warm-up
        var times = new List<double>();
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();
        string status = "";
        for (int i = 0; i < iterations; i++)
        {
            var sw = Stopwatch.StartNew();
            status = Procgen.Generate(BenchRequest(generator, size, (ulong)i, out _, out _)).Status;
            sw.Stop();
            times.Add(sw.Elapsed.TotalMilliseconds * 1e6 / ((double)w * h));
        }
        long alloc = (GC.GetAllocatedBytesForCurrentThread() - allocBefore) / iterations;
        times.Sort();
        double med = times[times.Count / 2], p95 = times[Math.Min(times.Count - 1, (int)Math.Ceiling(times.Count * 0.95) - 1)];
        stdout.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "{{\"impl\":\"csharp\",\"generator\":\"{0}\",\"w\":{1},\"h\":{2},\"iterations\":{3},\"ns_per_cell_median\":{4:F2},\"ns_per_cell_p95\":{5:F2},\"ms_median\":{6:F3},\"bytes_allocated_per_run\":{7},\"last_status\":\"{8}\"}}",
            generator, w, h, iterations, med, p95, med * w * h / 1e6, alloc, status));
        return 0;
    }

    /// <summary>Bench request: the size is clamped to the generator's limits (same rule as the C++ bench).</summary>
    internal static string BenchRequest(string generator, int size, ulong seed, out int w, out int h)
    {
        int max = generator switch { "path.td_route" or "wfc.tiled" => 128, "building.floorplan" => 32, "dungeon.bsp" => 513, "dungeon.graph" => 512, _ => 1025 };
        int s = Math.Min(Math.Max(size, 16), max);
        if (generator.StartsWith("maze.", StringComparison.Ordinal) && (s & 1) == 0) s--;
        w = s; h = s;
        string extra = generator switch
        {
            "path.td_route" => ",\"min_len\":2,\"max_len\":" + (s * s / 2).ToString(CultureInfo.InvariantCulture),
            "dungeon.graph" => ",\"rooms\":24",
            "building.floorplan" => ",\"floors\":4",
            _ => "",
        };
        return "{\"schema\":\"procgen-request.v1\",\"generator\":\"" + generator + "\",\"seed\":\"" + seed.ToString(CultureInfo.InvariantCulture) +
               "\",\"params\":{\"w\":" + s.ToString(CultureInfo.InvariantCulture) + ",\"h\":" + s.ToString(CultureInfo.InvariantCulture) + extra + "}}";
    }

    private static readonly uint[] Palette =
    {
        0x1E1E24, 0xE8E4D8, 0xC9A227, 0x4F86C6, 0x2F6B3A, 0x8C5A3C, 0x9B4F96, 0xD1495B,
        0x3FA7A2, 0x6C757D, 0xF2C14E, 0x5B8E7D, 0xBC4B51, 0x8AB0AB, 0x3E4E50, 0xF4F1DE,
    };

    private static int Render(string[] a, TextWriter stdout, TextWriter stderr)
    {
        string? input = null, output = null; int scale = 4;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "-o") { if (++i >= a.Length) return Usage(stderr, "-o needs a path"); output = a[i]; }
            else if (a[i] == "--scale") { if (++i >= a.Length || !int.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out scale) || scale < 1 || scale > 16) return Usage(stderr, "--scale needs 1-16"); }
            else if (input is null) input = a[i];
            else return Usage(stderr, "unexpected argument '" + a[i] + "'");
        }
        if (input is null || output is null) return Usage(stderr, "render needs <result.json> -o <out.png>");
        JsonValue v;
        try { v = JsonReader.Parse(File.ReadAllBytes(input)); }
        catch (JsonParseException) { stderr.WriteLine("error: " + input + " is not valid JSON"); return 1; }
        var grid = v.Get("grid");
        var gw = grid?.Get("w"); var gh = grid?.Get("h");
        var data = grid?.Get("layers")?.Get("tiles")?.Get("data");
        // Validate before any arithmetic: grids are at most 1025 x 1025 (spec limits).
        if (gw?.Kind != JsonKind.Int || gh?.Kind != JsonKind.Int || gw.Int < 1 || gh.Int < 1 || gw.Int > 1025 || gh.Int > 1025 || data?.Str is null)
        {
            stderr.WriteLine("error: " + input + " has no decodable grid.layers.tiles");
            return 1;
        }
        int w = (int)gw.Int, h = (int)gh.Int;
        byte[] cells;
        try { cells = DecodeU8(data.Str, w * h); }
        catch (FormatException) { stderr.WriteLine("error: tiles layer is not valid base64"); return 1; }
        int pw = w * scale, ph = h * scale;
        var raw = new byte[ph * ((pw * 3) + 1)];
        for (int y = 0; y < ph; y++)
        {
            int row = y * ((pw * 3) + 1);
            raw[row] = 0;
            for (int x = 0; x < pw; x++)
            {
                byte c = cells[((y / scale) * w) + (x / scale)];
                uint rgb = c == 255 ? 0xFFFFFFu : Palette[c % Palette.Length];
                int o = row + 1 + (x * 3);
                raw[o] = (byte)(rgb >> 16); raw[o + 1] = (byte)(rgb >> 8); raw[o + 2] = (byte)rgb;
            }
        }
        File.WriteAllBytes(output, Png(pw, ph, raw));
        stdout.WriteLine($"wrote {output} ({pw}x{ph})");
        return 0;
    }

    internal static byte[] DecodeU8(string b64, int n)
    {
        var bytes = Convert.FromBase64String(b64);
        var cells = new byte[n];
        int k = 0;
        for (int i = 0; i + 1 < bytes.Length; i += 2)
            for (int c = 0; c < bytes[i] && k < n; c++) cells[k++] = bytes[i + 1];
        return cells;
    }

    private static byte[] Png(int w, int h, byte[] raw)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        WriteBE(ihdr, 0, (uint)w); WriteBE(ihdr, 4, (uint)h);
        ihdr[8] = 8; ihdr[9] = 2; // 8-bit RGB
        Chunk(ms, "IHDR", ihdr);
        using (var z = new MemoryStream())
        {
            using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) zs.Write(raw);
            Chunk(ms, "IDAT", z.ToArray());
        }
        Chunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WriteBE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4]; WriteBE(len, 0, (uint)data.Length);
        s.Write(len);
        var td = new byte[4 + data.Length];
        Encoding.ASCII.GetBytes(type).CopyTo(td, 0);
        data.CopyTo(td, 4);
        s.Write(td);
        var crc = new byte[4]; WriteBE(crc, 0, Crc32(td));
        s.Write(crc);
    }

    private static uint Crc32(byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            c ^= b;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        }
        return c ^ 0xFFFFFFFF;
    }
}
