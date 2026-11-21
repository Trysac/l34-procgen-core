namespace Seedworks.Tests;

/// <summary>The typed facade must produce exactly the bytes of the equivalent JSON request.</summary>
public class TypedApiTests
{
    [Fact]
    public void FacadeEqualsJsonRequests()
    {
        Assert.Equal(Procgen.Generate(new GenRequest("maze.wilson", 42, "{\"w\":31,\"h\":31}")).Hash, Maze.Wilson(31, 31, 42).Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("maze.growing_tree", 5, "{\"w\":21,\"h\":21,\"mix\":{\"newest\":50,\"random\":50}}")).Hash, Maze.GrowingTree(21, 21, 5, 50, 50, 0).Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("dungeon.graph", 404, "{\"rooms\":16}")).Hash, Levels.GraphDungeon(16, 404).Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("wfc.tiled", 7, "{\"w\":12,\"h\":12,\"tileset\":\"pipes\"}")).Hash, Levels.Wfc(12, 12, 7, "pipes").Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("terrain.fbm", 3, "{\"w\":20,\"h\":10,\"bands\":[100,200]}")).Hash, Maps.Terrain(20, 10, 3, bands: new[] { 100, 200 }).Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("path.td_route", 9, "{\"goal\":\"S\"}")).Hash, Maps.TowerDefenseRoute(24, 16, 9, goal: 'S').Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("building.floorplan", 2, "{\"entrance_side\":\"W\"}")).Hash, Levels.Floorplan(8, 6, 2, entranceSide: 'W').Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("dungeon.bsp", 1, "{\"corridor\":\"straight\"}")).Hash, Levels.BspDungeon(64, 48, 1, straightCorridors: true).Hash);
        Assert.Equal(Procgen.Generate(new GenRequest("cave.cellular", 8, null)).Hash, Maps.Cave(64, 48, 8).Hash);
        foreach (var r in new[] { Maze.Backtracker(11, 11, 1), Maze.Prim(11, 11, 1), Maze.Kruskal(11, 11, 1), Maze.Eller(11, 11, 1) }) Assert.True(r.IsOk);
    }

    [Fact]
    public void LayersDecode()
    {
        var t = ResultLayers.Decode(Maps.Terrain(30, 20, 1), "height");
        Assert.NotNull(t);
        Assert.Equal(600, t.Value.Cells.Length);
        Assert.All(t.Value.Cells, v => Assert.InRange(v, 0, 65535));
        var m = ResultLayers.Decode(Maze.Wilson(11, 11, 1))!.Value;
        Assert.Equal(1, m.Cells[(1 * 11) + 1]);
        Assert.Null(ResultLayers.Decode(Procgen.Generate("{}")));
    }
}
