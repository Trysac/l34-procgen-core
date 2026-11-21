using System.IO;
using Seedworks.Cli;
using Seedworks.Json;

namespace Seedworks.Tests;

/// <summary>The pgk contract (spec/cli-help.txt) and the regressions found by the C++ crossdiff.</summary>
public class CliTests
{
    private static (int Code, string Out, string Err) Pgk(params string[] args)
    {
        var o = new StringWriter { NewLine = "\n" };
        var e = new StringWriter { NewLine = "\n" };
        int code = Program.Run(args, o, e);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void HelpIsTheContractText()
    {
        var help = File.ReadAllText(Path.Combine(TestUtil.RepoRoot, "spec", "cli-help.txt")).Replace("\r\n", "\n");
        Assert.Equal(help, Pgk("--help").Out);
        Assert.Equal(2, Pgk().Code);
        Assert.Equal(2, Pgk("nope").Code);
        Assert.Equal("pgk 1.0.0 (csharp, spec 1.0.0)\n", Pgk("--version").Out);
    }

    [Fact]
    public void ExitCodesFollowTheStatus()
    {
        Assert.Equal(0, Pgk("gen", "--generator", "maze.prim", "--seed", "1", "--param", "w=11", "--param", "h=11").Code);
        Assert.Equal(4, Pgk("gen", "--generator", "maze.prim", "--seed", "1", "--param", "w=12").Code);
        var contradiction = "{\"tiles\":[{\"name\":\"a\",\"weight\":1,\"sockets\":[1,2,3,4]}]}";
        Assert.Equal(3, Pgk("gen", "--generator", "wfc.tiled", "--seed", "1", "--param", "tileset=" + contradiction).Code);
        Assert.Equal(2, Pgk("gen", "--generator", "maze.prim").Code);
        Assert.Equal(2, Pgk("gen", "--generator", "maze.prim", "--seed", "1", "--param", "=3").Code);
    }

    [Fact]
    public void NonCanonicalJsonParamsAreStrings()
    {
        // Crossdiff finding F4: `--param w=1e1` crashed the C# CLI.
        Assert.Equal(JsonKind.String, Program.ParseParam("1e1").Kind);
        Assert.Equal(JsonKind.String, Program.ParseParam("[1,2.5]").Kind);
        Assert.Equal(JsonKind.Int, Program.ParseParam("31").Kind);
        Assert.Equal(JsonKind.String, Program.ParseParam("L").Kind);
        var r = Pgk("gen", "--generator", "maze.prim", "--seed", "1", "--param", "w=1e1");
        Assert.Equal(4, r.Code);
        Assert.Contains("\"code\":\"type\",\"param\":\"w\"", r.Out, StringComparison.Ordinal);
    }

    [Fact]
    public void TilesetOfTheWrongTypeIsATypeError()
    {
        // Crossdiff finding F2: a number is neither a name nor an inline object.
        var r = Procgen.Generate("{\"schema\":\"procgen-request.v1\",\"generator\":\"wfc.tiled\",\"seed\":\"7\",\"params\":{\"tileset\":3}}");
        Assert.Contains("{\"code\":\"type\",\"param\":\"tileset\"}", r.Json, StringComparison.Ordinal);
    }

    [Fact]
    public void HashesAndCheckWork()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "sw-cli-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            var f = Path.Combine(tmp, "r.jsonl");
            File.WriteAllText(f, "{\"schema\":\"procgen-request.v1\",\"generator\":\"maze.prim\",\"seed\":\"1\",\"params\":{\"w\":7,\"h\":7}}\r\n\n{bad\n");
            var lines = Pgk("hashes", f).Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(2, lines.Length);
            Assert.EndsWith(" ok", lines[0], StringComparison.Ordinal);
            Assert.EndsWith(" invalid_params", lines[1], StringComparison.Ordinal);
            var res = Path.Combine(tmp, "o.json");
            Assert.Equal(0, Pgk("gen", "--generator", "maze.prim", "--seed", "1", "--param", "w=7", "--param", "h=7", "-o", res).Code);
            Assert.Equal(lines[0].Split(' ')[0] + "\n", Pgk("hash", res).Out);
            Assert.Equal(0, Pgk("render", res, "-o", Path.Combine(tmp, "o.png")).Code);
            Assert.True(new FileInfo(Path.Combine(tmp, "o.png")).Length > 50);
            Assert.Equal(1, Pgk("check", tmp).Code);
            Assert.Equal(0, Pgk("check", Path.Combine(TestUtil.RepoRoot, "spec", "fixtures")).Code);
            Assert.Contains("\"impl\":\"csharp\"", Pgk("bench", "--generator", "maze.prim", "--size", "33", "--iterations", "3").Out, StringComparison.Ordinal);
            Assert.Equal(13, Pgk("list").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        }
        finally { Directory.Delete(tmp, true); }
    }
}
