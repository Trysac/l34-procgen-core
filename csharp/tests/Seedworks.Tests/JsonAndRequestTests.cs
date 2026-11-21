using System.Text;
using System.Text.Json;
using Seedworks.Json;

namespace Seedworks.Tests;

public class JsonAndRequestTests
{
    private const string H = "{\"schema\":\"procgen-request.v1\",";

    private static string Errors(string request)
    {
        var r = Procgen.Generate(request);
        Assert.Equal("invalid_params", r.Status);
        var doc = JsonDocument.Parse(r.Json).RootElement;
        return string.Join(";", doc.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("param").GetString() + "/" + e.GetProperty("code").GetString()));
    }

    [Theory]
    [InlineData("{", "$/json")]
    [InlineData("", "$/json")]
    [InlineData("[]", "$/type")]
    [InlineData("42", "$/type")]
    [InlineData("{\"a\":1,\"a\":2}", "$/duplicate_key")]
    [InlineData("{\"a\":1,}", "$/json")]
    [InlineData("{\"a\":01}", "$/json")]
    [InlineData("{\"a\":\"\\x\"}", "$/json")]
    [InlineData("{\"a\":\"\\ud800\"}", "$/json")]
    [InlineData("{\"a\":tru}", "$/json")]
    [InlineData("{} x", "$/json")]
    [InlineData("{\"a\":[[[[[[[[[[[[[[[[1]]]]]]]]]]]]]]]]}", "$/depth")]
    public void RejectsMalformedJson(string text, string expected) => Assert.Equal(expected, Errors(text));

    [Fact]
    public void DepthSixteenIsAcceptedByTheParser()
    {
        string sixteen = "{\"a\":" + new string('[', 15) + "1" + new string(']', 15) + "}";
        var v = JsonReader.Parse(Encoding.UTF8.GetBytes(sixteen));
        Assert.Equal(JsonKind.Object, v.Kind);
    }

    [Fact]
    public void RejectsInvalidUtf8AndRawControls()
    {
        Assert.Throws<JsonParseException>(() => JsonReader.Parse(new byte[] { (byte)'"', 0xC0, 0x80, (byte)'"' }));
        Assert.Throws<JsonParseException>(() => JsonReader.Parse(new byte[] { (byte)'"', 0xED, 0xA0, 0x80, (byte)'"' }));
        Assert.Throws<JsonParseException>(() => JsonReader.Parse(new byte[] { (byte)'"', 0x01, (byte)'"' }));
        Assert.Throws<JsonParseException>(() => JsonReader.Parse(new byte[] { (byte)'"', 0xE2, 0x82 }));
        var ok = JsonReader.Parse(Encoding.UTF8.GetBytes("\"ñ😀\\u00e9\\ud83d\\ude00\""));
        Assert.Equal("ñ😀é😀", ok.Str);
    }

    [Fact]
    public void ClassifiesIntegers()
    {
        Assert.Equal(JsonKind.Int, JsonReader.Parse(Encoding.ASCII.GetBytes("-9223372036854775808")).Kind);
        Assert.Equal(JsonKind.NonInt, JsonReader.Parse(Encoding.ASCII.GetBytes("9223372036854775808")).Kind);
        Assert.Equal(JsonKind.NonInt, JsonReader.Parse(Encoding.ASCII.GetBytes("31.0")).Kind);
        Assert.Equal(JsonKind.NonInt, JsonReader.Parse(Encoding.ASCII.GetBytes("1e2")).Kind);
        Assert.Equal(0, JsonReader.Parse(Encoding.ASCII.GetBytes("-0")).Int);
    }

    [Fact]
    public void CanonicalSortsKeysAndEscapes()
    {
        var v = JsonReader.Parse(Encoding.UTF8.GetBytes("{ \"b\" : [1, -2], \"a\" : \"x\\n\\u0001\\\"é\", \"A\": null, \"t\": true }"));
        Assert.Equal("{\"A\":null,\"a\":\"x\\n\\u0001\\\"é\",\"b\":[1,-2],\"t\":true}", Canonical.Serialize(v));
        Assert.Throws<FormatException>(() => Canonical.Serialize(JsonReader.Parse(Encoding.ASCII.GetBytes("[1.5]"))));
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", Canonical.Hash(""));
    }

    [Theory]
    [InlineData("{\"generator\":\"maze.prim\",\"seed\":\"1\"}", "schema/invalid")]
    [InlineData(H + "\"generator\":\"maze.nope\",\"seed\":\"1\"}", "generator/unknown")]
    [InlineData(H + "\"generator\":7,\"seed\":\"1\"}", "generator/unknown")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"01\"}", "seed/invalid")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"-1\"}", "seed/invalid")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"18446744073709551616\"}", "seed/invalid")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":42}", "seed/invalid")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"1\",\"params\":[]}", "params/type")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"1\",\"x\":1}", "x/unknown")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"1\",\"params\":{\"w\":32,\"h\":3,\"braid\":101,\"q\":1}}", "braid/range;h/range;q/unknown;w/odd")]
    [InlineData(H + "\"generator\":\"maze.prim\",\"seed\":\"1\",\"params\":{\"w\":31.0,\"h\":\"31\"}}", "h/type;w/type")]
    [InlineData(H + "\"generator\":\"maze.growing_tree\",\"seed\":\"1\",\"params\":{\"mix\":{\"newest\":50}}}", "mix/sum")]
    [InlineData(H + "\"generator\":\"maze.growing_tree\",\"seed\":\"1\",\"params\":{\"mix\":{\"other\":100}}}", "mix/type")]
    [InlineData(H + "\"generator\":\"terrain.fbm\",\"seed\":\"1\",\"params\":{\"bands\":[5,3]}}", "bands/order")]
    [InlineData(H + "\"generator\":\"terrain.fbm\",\"seed\":\"1\",\"params\":{\"bands\":[]}}", "bands/range")]
    [InlineData(H + "\"generator\":\"path.td_route\",\"seed\":\"1\",\"params\":{\"min_len\":50,\"max_len\":40,\"goal\":\"X\"}}", "goal/invalid;min_len/order")]
    [InlineData(H + "\"generator\":\"dungeon.bsp\",\"seed\":\"1\",\"params\":{\"w\":16,\"min_room\":32}}", "min_room/too_large")]
    [InlineData(H + "\"generator\":\"dungeon.graph\",\"seed\":\"1\",\"params\":{\"min_size\":9,\"max_size\":8}}", "min_size/order")]
    [InlineData(H + "\"generator\":\"wfc.tiled\",\"seed\":\"1\",\"params\":{\"tileset\":\"lava\"}}", "tileset/invalid")]
    [InlineData(H + "\"generator\":\"wfc.tiled\",\"seed\":\"1\",\"params\":{\"tileset\":{\"tiles\":[{\"name\":\"A\",\"weight\":1,\"sockets\":[0,0,0,0]}]}}}", "tileset/invalid")]
    [InlineData(H + "\"generator\":\"building.floorplan\",\"seed\":\"1\",\"params\":{\"rooms\":[{\"type\":\"spa\",\"min_area\":3}]}}", "rooms/invalid")]
    public void ValidatesRequests(string request, string expected) => Assert.Equal(expected, Errors(request));

    [Fact]
    public void RejectsOversizedRequests()
    {
        string big = H + "\"pad\":\"" + new string('x', 70000) + "\"}";
        Assert.Equal("$/too_large", Errors(big));
    }

    [Fact]
    public void InvalidResultsEchoGeneratorAndSeedOrNull()
    {
        var r = JsonDocument.Parse(Procgen.Generate(H + "\"generator\":\"maze.prim\",\"seed\":\"x\",\"params\":{\"w\":2}}").Json).RootElement;
        Assert.Equal("maze.prim", r.GetProperty("generator").GetString());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("seed").ValueKind);
        Assert.Equal("1.0.0", r.GetProperty("spec_version").GetString());
    }

    [Fact]
    public void ParamsDefaultsAreEchoed()
    {
        var r = TestUtil.Run("dungeon.bsp", 1);
        Assert.Equal("{\"corridor\":\"L\",\"h\":48,\"max_depth\":4,\"min_room\":4,\"w\":64}", r.GetProperty("params").GetRawText());
    }

    [Fact]
    public void SameRequestSameBytes()
    {
        foreach (var g in Procgen.GeneratorIds)
        {
            var a = Procgen.Generate(new GenRequest(g, 12345));
            var b = Procgen.Generate(new GenRequest(g, 12345));
            Assert.Equal(a.Json, b.Json);
            Assert.Equal(64, a.Hash.Length);
        }
    }

    [Fact]
    public void MaxSeedIsAccepted()
    {
        var r = Procgen.Generate(new GenRequest("maze.kruskal", ulong.MaxValue, "{\"w\":11,\"h\":11}"));
        Assert.True(r.IsOk);
        Assert.Contains("\"seed\":\"18446744073709551615\"", r.Json, StringComparison.Ordinal);
    }

    [Fact]
    public void AcceptsAllBuiltInTilesetsAndInlineTilesets()
    {
        foreach (var t in new[] { "paths", "pipes", "dungeon" })
            Assert.NotEqual("invalid_params", Procgen.Generate(new GenRequest("wfc.tiled", 3, "{\"w\":8,\"h\":8,\"tileset\":\"" + t + "\"}")).Status);
        var inline = "{\"w\":6,\"h\":6,\"tileset\":{\"tiles\":[{\"name\":\"a\",\"weight\":2,\"sockets\":[0,0,0,0]},{\"name\":\"b\",\"weight\":1,\"sockets\":[0,0,0,0]}]}}";
        Assert.True(Procgen.Generate(new GenRequest("wfc.tiled", 3, inline)).IsOk);
    }
}
