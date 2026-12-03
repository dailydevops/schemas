namespace NetEvolve.Schemas.Xml.Text.NameTable;

using System;

/// <summary>Provides the random per-table seed that keeps name hashes unpredictable (hash-flooding defense).</summary>
internal static class HashSeed
{
    /// <summary>Gets a fresh random seed; called once per table instance, never per lookup.</summary>
    /// <returns>The seed.</returns>
    // Guid.NewGuid draws from the OS CSPRNG on every target, including netstandard2.0, where Random.Shared does not exist.
    internal static uint Next() => unchecked((uint)Guid.NewGuid().GetHashCode());

    /// <summary>Computes the seeded FNV-1a hash over the UTF-16 code units of a name.</summary>
    /// <param name="text">The characters.</param>
    /// <param name="seed">The table seed, mixed into the initial state.</param>
    /// <returns>The hash.</returns>
    internal static int Fnv1a(ReadOnlySpan<char> text, uint seed)
    {
        var hash = 2166136261u ^ seed;
        foreach (var c in text)
        {
            hash = (hash ^ c) * 16777619u;
        }

        return (int)(hash ^ (hash >> 15));
    }
}
