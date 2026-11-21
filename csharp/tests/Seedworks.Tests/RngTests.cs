using Seedworks.Core;

namespace Seedworks.Tests;

public class RngTests
{
    [Fact]
    public void Pcg32MatchesReferenceVector()
    {
        // pcg32-demo: pcg32_srandom_r(&rng, 42u, 54u)
        var p = new Pcg32(42, 54);
        uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
        foreach (uint e in expected) Assert.Equal(e, p.NextU32());
    }

    [Fact]
    public void SplitMix64MatchesReferenceVector()
    {
        ulong s = 0;
        Assert.Equal(0xe220a8397b1dcdafUL, Hashing.SplitMix64(ref s));
        Assert.Equal(0x6e789e6aa1b965f4UL, Hashing.SplitMix64(ref s));
        Assert.Equal(0x06c45d188009454fUL, Hashing.SplitMix64(ref s));
    }

    [Theory]
    [InlineData("", 0xcbf29ce484222325UL)]
    [InlineData("a", 0xaf63dc4c8601ec8cUL)]
    [InlineData("foobar", 0x85944171f73967e8UL)]
    public void Fnv1a64MatchesReference(string s, ulong h) => Assert.Equal(h, Hashing.Fnv1a64(s));

    [Fact]
    public void BoundedStaysInRangeAndCoversAllValues()
    {
        var p = new Pcg32(1, 2);
        var seen = new bool[7];
        for (int i = 0; i < 10000; i++)
        {
            uint v = p.Bounded(7);
            Assert.True(v < 7);
            seen[v] = true;
        }
        Assert.All(seen, Assert.True);
        Assert.Equal(0u, p.Bounded(1));
    }

    [Fact]
    public void BoundedRejectsBiasedLowValues()
    {
        // n = 2^31 + 1 rejects about half of the draws; the result must still be < n.
        var p = new Pcg32(3, 4);
        for (int i = 0; i < 1000; i++) Assert.True(p.Bounded(0x80000001u) < 0x80000001u);
    }

    [Fact]
    public void ShuffleIsAPermutationAndWeightedRespectsWeights()
    {
        var p = new Pcg32(5, 6);
        var a = new[] { 0, 1, 2, 3, 4, 5, 6, 7 };
        p.Shuffle(a, a.Length);
        Array.Sort(a);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7 }, a);
        var counts = new int[3];
        for (int i = 0; i < 30000; i++) counts[p.Weighted(new[] { 1, 0 + 2, 7 }, 3)]++;
        Assert.InRange(counts[0], 2400, 3600);
        Assert.InRange(counts[2], 20000, 22000);
    }

    [Fact]
    public void RangeIsInclusive()
    {
        var p = new Pcg32(7, 8);
        int lo = int.MaxValue, hi = int.MinValue;
        for (int i = 0; i < 2000; i++)
        {
            int v = p.Range(-3, 3);
            lo = Math.Min(lo, v); hi = Math.Max(hi, v);
        }
        Assert.Equal(-3, lo);
        Assert.Equal(3, hi);
    }

    [Fact]
    public void GeneratorStreamsDependOnIdAndSeed()
    {
        Assert.NotEqual(Pcg32.ForGenerator(1, "maze.prim").NextU32(), Pcg32.ForGenerator(1, "maze.wilson").NextU32());
        Assert.NotEqual(Pcg32.ForGenerator(1, "maze.prim").NextU32(), Pcg32.ForGenerator(2, "maze.prim").NextU32());
        Assert.Equal(Pcg32.ForGenerator(9, "maze.prim").NextU32(), Pcg32.ForGenerator(9, "maze.prim").NextU32());
    }
}
