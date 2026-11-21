using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Seedworks.Json;

namespace Seedworks.Tests;

/// <summary>The 260 golden cases of spec/fixtures (common R4 §5).</summary>
public class GoldenTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var line in File.ReadAllLines(Path.Combine(TestUtil.RepoRoot, "spec", "fixtures", "golden.jsonl")))
        {
            if (line.Length == 0) continue;
            var d = JsonDocument.Parse(line).RootElement;
            yield return new object[] { d.GetProperty("id").GetString()!, d.GetProperty("request").GetRawText(), d.GetProperty("hash").GetString()! };
        }
    }

    [Fact]
    public void ThereAre260Cases() => Assert.Equal(260, Cases().Count());

    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesGoldenHash(string id, string request, string hash)
    {
        var canonical = Canonical.Serialize(JsonReader.Parse(Encoding.UTF8.GetBytes(request)));
        Assert.True(Procgen.Generate(canonical).Hash == hash, id);
    }

    [Fact]
    public void FullResultsMatchTheirHash()
    {
        var files = Directory.GetFiles(Path.Combine(TestUtil.RepoRoot, "spec", "fixtures", "full"), "*.json");
        Assert.Equal(26, files.Length);
        foreach (var f in files)
        {
            var v = JsonReader.Parse(File.ReadAllBytes(f));
            var req = JsonValue.NewObject().Set("schema", "procgen-request.v1").Set("generator", v.Get("generator")!).Set("seed", v.Get("seed")!).Set("params", v.Get("params")!);
            Assert.Equal(Canonical.Serialize(v), Procgen.Generate(Canonical.Serialize(req)).Json);
        }
    }
}
