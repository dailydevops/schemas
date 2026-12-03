namespace NetEvolve.Schemas.Xml.Dtd.Validation.Identity;

using System;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// The set of the ID values of one document. A lookup takes a character span and allocates nothing; the names live in one
/// shared buffer (<see cref="DtdNameStore"/>), so adding a value costs a few integers and no string.
/// </summary>
/// <remarks>
/// Open addressing with linear probing over a power-of-two bucket array (load factor at most one half) and the stored full
/// hashes for the rehash; every hash match is confirmed by comparing the characters, so distinct names with equal hashes
/// stay distinct. <see cref="Clear"/> keeps the capacity for the next document. Not thread-safe.
/// </remarks>
internal sealed class DtdIdTable
{
    private const int MinBuckets = 64;
    private const int MaxBuckets = 1 << 30;

    private readonly DtdNameStore _names = new();
    private readonly uint _seed;
    private int[] _starts = new int[32];
    private int[] _lengths = new int[32];
    private int[] _hashes = new int[32];
    private int[] _buckets = new int[MinBuckets]; // entry + 1; zero is an empty slot
    private int _count;

    /// <summary>Initializes a new instance of the <see cref="DtdIdTable"/> class with a random hash seed.</summary>
    internal DtdIdTable()
        : this(HashSeed.Next()) { }

    /// <summary>Initializes a new instance of the <see cref="DtdIdTable"/> class with a fixed hash seed (tests).</summary>
    /// <param name="seed">The hash seed.</param>
    internal DtdIdTable(uint seed) => _seed = seed;

    /// <summary>Gets the number of stored values.</summary>
    internal int Count => _count;

    /// <summary>Determines whether the table holds the value.</summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the table holds the value.</returns>
    internal bool Contains(ReadOnlySpan<char> value) => Find(value, Hash(value)) >= 0;

    /// <summary>Gets the position of a value in the order of insertion.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The zero-based position, or -1 when the table does not hold the value.</returns>
    internal int IndexOf(ReadOnlySpan<char> value) => Find(value, Hash(value));

    /// <summary>Adds a value unless the table holds it or already holds <paramref name="limit"/> values.</summary>
    /// <param name="value">The value.</param>
    /// <param name="limit">The most values the table may hold; at least one.</param>
    /// <returns>What happened.</returns>
    internal DtdIdAddResult TryAdd(ReadOnlySpan<char> value, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var hash = Hash(value);
        if (Find(value, hash) >= 0)
        {
            return DtdIdAddResult.Duplicate;
        }

        if (_count >= limit)
        {
            return DtdIdAddResult.LimitExceeded;
        }

        if (_count == _starts.Length)
        {
            var size = (int)Math.Min(_starts.Length * 2L, int.MaxValue);
            Array.Resize(ref _starts, size);
            Array.Resize(ref _lengths, size);
            Array.Resize(ref _hashes, size);
        }

        if ((_count + 1L) * 2 > _buckets.Length && _buckets.Length < MaxBuckets)
        {
            Rehash(_buckets.Length * 2);
        }

        _starts[_count] = _names.Append(value);
        _lengths[_count] = value.Length;
        _hashes[_count] = hash;
        Insert(hash, _count);
        _count++;

        return DtdIdAddResult.Added;
    }

    /// <summary>Forgets every value and keeps the capacity.</summary>
    internal void Clear()
    {
        if (_count > 0)
        {
            Array.Clear(_buckets, 0, _buckets.Length);
        }

        _count = 0;
        _names.Clear();
    }

    private int Find(ReadOnlySpan<char> value, int hash)
    {
        var mask = _buckets.Length - 1;
        for (var slot = hash & mask; ; slot = (slot + 1) & mask)
        {
            var entry = _buckets[slot];
            if (entry == 0)
            {
                return -1;
            }

            var index = entry - 1;
            if (
                _hashes[index] == hash
                && _lengths[index] == value.Length
                && value.SequenceEqual(_names.Get(_starts[index], _lengths[index]))
            )
            {
                return index;
            }
        }
    }

    private void Insert(int hash, int index)
    {
        var mask = _buckets.Length - 1;
        var slot = hash & mask;
        while (_buckets[slot] != 0)
        {
            slot = (slot + 1) & mask;
        }

        _buckets[slot] = index + 1;
    }

    private void Rehash(int bucketCount)
    {
        _buckets = new int[bucketCount];
        for (var i = 0; i < _count; i++)
        {
            Insert(_hashes[i], i);
        }
    }

    // Seeded FNV-1a over the UTF-16 code units; the per-instance seed defeats precomputed collision sets.
    private int Hash(ReadOnlySpan<char> value) => HashSeed.Fnv1a(value, _seed);
}
