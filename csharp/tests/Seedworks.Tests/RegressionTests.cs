using System.IO;
using System.Text.Json;

namespace Seedworks.Tests;

/// <summary>Regressions found by the independent reviews (docs/reviews/).</summary>
public class RegressionTests
{
    private const string H = "{\"schema\":\"procgen-request.v1\",";

    private static string Errors(string request)
    {
        var doc = JsonDocument.Parse(Procgen.Generate(request).Json).RootElement;
        return string.Join(";", doc.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("param").GetString() + "/" + e.GetProperty("code").GetString()));
    }

    [Fact]
    public void ErrorsAreSortedByUtf8Bytes()
    {
        // CR-1 / AR-1: U+FF01 (EF BC 81) sorts before U+1F600 (F0 9F 98 80) in UTF-8, after it in UTF-16.
        Assert.Equal("！/unknown;😀/unknown", Errors(H + "\"generator\":\"maze.prim\",\"seed\":\"1\",\"params\":{\"😀\":1,\"！\":1}}"));
        Assert.True(Procgen.Utf8Compare("！", "😀") < 0);
        Assert.True(string.CompareOrdinal("！", "😀") > 0);
    }

    [Fact]
    public void MixReportsOneCodeTypeFirst()
    {
        // CR-2: a type problem stops the checks of that parameter (spec §2.2).
        Assert.Equal("mix/type", Errors(H + "\"generator\":\"maze.growing_tree\",\"seed\":\"1\",\"params\":{\"mix\":{\"newest\":200,\"foo\":1}}}"));
        Assert.Equal("mix/range", Errors(H + "\"generator\":\"maze.growing_tree\",\"seed\":\"1\",\"params\":{\"mix\":{\"newest\":200}}}"));
    }

    [Fact]
    public void AlgoVersionOneIsAcceptedAndNotEchoed()
    {
        var plain = Procgen.Generate(H + "\"generator\":\"maze.prim\",\"seed\":\"3\",\"params\":{\"w\":7,\"h\":7}}");
        var versioned = Procgen.Generate(H + "\"generator\":\"maze.prim\",\"seed\":\"3\",\"algo_version\":\"1\",\"params\":{\"w\":7,\"h\":7}}");
        Assert.Equal(plain.Json, versioned.Json);
        Assert.Equal("algo_version/invalid", Errors(H + "\"generator\":\"maze.prim\",\"seed\":\"3\",\"algo_version\":\"2\"}"));
        Assert.Equal("algo_version/invalid", Errors(H + "\"generator\":\"maze.prim\",\"seed\":\"3\",\"algo_version\":1}"));
    }

    [Fact]
    public void NullIsAnArgumentErrorAndLoneSurrogatesAreInvalidJson()
    {
        Assert.Throws<ArgumentNullException>(() => Procgen.Generate((string)null!));
        Assert.Throws<ArgumentNullException>(() => Procgen.Generate((byte[])null!));
        Assert.Equal("$/json", Errors("{\"a\":\"\ud800\"}"));
    }

    [Fact]
    public void SixtyFourTileTilesetUsesTheFullMask()
    {
        var tiles = string.Join(",", Enumerable.Range(0, 64).Select(i => "{\"name\":\"t" + i + "\",\"weight\":1,\"sockets\":[0,0,0,0]}"));
        var r = Procgen.Generate(H + "\"generator\":\"wfc.tiled\",\"seed\":\"5\",\"params\":{\"w\":16,\"h\":16,\"tileset\":{\"tiles\":[" + tiles + "]}}}");
        Assert.True(r.IsOk);
        Assert.True(JsonDocument.Parse(r.Json).RootElement.GetProperty("stats").GetProperty("distinct_tiles").GetInt32() > 32);
    }

    [Fact]
    public void RegressionRequestsAreValidJsonLines()
    {
        var lines = File.ReadAllLines(Path.Combine(TestUtil.RepoRoot, "spec", "fixtures", "regressions.jsonl")).Where(l => l.Length > 0).ToList();
        Assert.True(lines.Count >= 5);
        foreach (var l in lines) Assert.NotNull(Procgen.Generate(l).Status);
    }
}
