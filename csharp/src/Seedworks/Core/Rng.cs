namespace Seedworks.Core;

/// <summary>Hashing helpers of the determinism contract (spec §1.1–1.2).</summary>
public static class Hashing
{
    /// <summary>FNV-1a 64 over the ASCII bytes of <paramref name="text"/>.</summary>
    public static ulong Fnv1a64(string text)
    {
        ulong h = 0xcbf29ce484222325UL;
        foreach (char ch in text)
        {
            h ^= (byte)ch;
            h *= 0x100000001b3UL;
        }
        return h;
    }

    /// <summary>SplitMix64: advances <paramref name="state"/> and returns the next output.</summary>
    public static ulong SplitMix64(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}

/// <summary>PCG32 XSH-RR (spec §1.3) plus the derived draws of §1.5.</summary>
public sealed class Pcg32
{
    private ulong _state;
    private readonly ulong _inc;

    /// <summary>O'Neill's pcg32_srandom_r.</summary>
    public Pcg32(ulong initState, ulong initSeq)
    {
        _state = 0;
        _inc = (initSeq << 1) | 1UL;
        Step();
        _state += initState;
        Step();
    }

    /// <summary>The stream of one generator for one seed (spec §1.4).</summary>
    public static Pcg32 ForGenerator(ulong seed, string generatorId)
    {
        ulong s = seed ^ Hashing.Fnv1a64(generatorId);
        ulong a = Hashing.SplitMix64(ref s);
        ulong b = Hashing.SplitMix64(ref s);
        return new Pcg32(a, b);
    }

    private void Step() => _state = (_state * 6364136223846793005UL) + _inc;

    /// <summary>Next 32-bit output.</summary>
    public uint NextU32()
    {
        ulong old = _state;
        Step();
        uint xorshifted = (uint)(((old >> 18) ^ old) >> 27);
        int rot = (int)(old >> 59);
        return (xorshifted >> rot) | (xorshifted << ((32 - rot) & 31));
    }

    /// <summary>Uniform integer in [0, n) with Lemire's method and rejection; n ≥ 1.</summary>
    public uint Bounded(uint n)
    {
        uint x = NextU32();
        ulong m = (ulong)x * n;
        uint l = (uint)m;
        if (l < n)
        {
            uint t = (0u - n) % n;
            while (l < t)
            {
                x = NextU32();
                m = (ulong)x * n;
                l = (uint)m;
            }
        }
        return (uint)(m >> 32);
    }

    /// <summary>Uniform integer in [0, n) for a positive int.</summary>
    public int Below(int n) => (int)Bounded((uint)n);

    /// <summary>Uniform integer in [lo, hi], inclusive.</summary>
    public int Range(int lo, int hi) => lo + (int)Bounded((uint)(hi - lo + 1));

    /// <summary>True with probability pct/100.</summary>
    public bool Chance(int pct) => Bounded(100) < (uint)pct;

    /// <summary>Fisher-Yates, descending.</summary>
    public void Shuffle(int[] a, int len)
    {
        for (int i = len - 1; i >= 1; i--)
        {
            int j = (int)Bounded((uint)(i + 1));
            (a[i], a[j]) = (a[j], a[i]);
        }
    }

    /// <summary>Weighted choice over positive integer weights.</summary>
    public int Weighted(int[] weights, int len)
    {
        long total = 0;
        for (int i = 0; i < len; i++) total += weights[i];
        uint r = Bounded((uint)total);
        long cum = 0;
        // Linear scan returns the same index as a binary search over the cumulative sums.
        for (int i = 0; i < len; i++)
        {
            cum += weights[i];
            if (cum > r) return i;
        }
        return len - 1;
    }
}
