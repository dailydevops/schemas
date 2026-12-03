namespace NetEvolve.Schemas.Xml.Text.NameTable;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The storage of a <see cref="ConcurrentNameTable"/> and of its snapshots: the strings and their hashes by symbol, and the open addressing
/// buckets (symbol plus one, zero is a free slot). The arrays only grow by appending: an entry below the count never changes, so a reader
/// that holds a state and a count reads without a lock, and a snapshot is a state with a count.
/// </summary>
/// <remarks>
/// The writer holds the lock of the table, writes the string and the hash, raises the count, and only then publishes the bucket, so a reader
/// that sees a bucket also sees the string and a count that covers it. Growth builds new arrays and swaps the state; a reader of the old state
/// stays correct for everything that was below the count when the state was replaced.
/// </remarks>
internal sealed class NameTableState
{
    internal const int MinBuckets = 8;
    internal const int MaxBuckets = 1 << 30;

    internal NameTableState(string[] strings, int[] hashes, int[] buckets)
    {
        Strings = strings;
        Hashes = hashes;
        Buckets = buckets;
    }

    internal string[] Strings { get; }

    internal int[] Hashes { get; }

    internal int[] Buckets { get; }

    /// <summary>Finds a name among the first <paramref name="count"/> symbols.</summary>
    /// <param name="text">The characters of the name.</param>
    /// <param name="hash">The hash of the characters.</param>
    /// <param name="count">The number of symbols that are visible.</param>
    /// <param name="symbol">The handle when found.</param>
    /// <returns><see langword="true"/> when the name is among the visible symbols.</returns>
    internal bool Find(ReadOnlySpan<char> text, int hash, int count, out XmlSymbol symbol)
    {
        var buckets = Buckets;
        var mask = buckets.Length - 1;
        for (var slot = hash & mask; ; slot = (slot + 1) & mask)
        {
            var entry = Volatile.Read(ref buckets[slot]);
            if (entry == 0)
            {
                symbol = default;
                return false;
            }

            var index = entry - 1;
            if (index < count && Hashes[index] == hash && text.SequenceEqual(Strings[index].AsSpan()))
            {
                symbol = new XmlSymbol(index);
                return true;
            }
        }
    }

    /// <summary>Publishes a symbol in the buckets; the caller holds the lock and has written the string, the hash, and the count.</summary>
    /// <param name="hash">The hash.</param>
    /// <param name="index">The symbol.</param>
    internal void Insert(int hash, int index)
    {
        var mask = Buckets.Length - 1;
        var slot = hash & mask;
        while (Volatile.Read(ref Buckets[slot]) != 0)
        {
            slot = (slot + 1) & mask;
        }

        Volatile.Write(ref Buckets[slot], index + 1);
    }

    /// <summary>Gets the number of buckets that hold a number of symbols at a load of at most one half.</summary>
    /// <param name="symbols">The number of symbols.</param>
    /// <returns>A power of two.</returns>
    internal static int BucketsFor(long symbols)
    {
        var buckets = MinBuckets;
        while (buckets < MaxBuckets && buckets < symbols * 2L)
        {
            buckets <<= 1;
        }

        return buckets;
    }
}
