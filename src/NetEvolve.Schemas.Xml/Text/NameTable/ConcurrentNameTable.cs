namespace NetEvolve.Schemas.Xml.Text.NameTable;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// An <see cref="XmlNameTable"/> that many threads intern into and read from at the same time, so that one table can be shared by
/// documents that are read in parallel (AP11 option C). Equal names share one symbol and one string instance for every thread.
/// </summary>
/// <remarks>
/// <para>
/// A name that is already interned is found without a lock and without an allocation; a new name takes a short lock. Symbols are issued
/// in order and never change, so <see cref="Snapshot"/> is cheap: it is a frozen, lock-free table over the symbols that exist at that moment.
/// Pass a snapshot to readers that must not intern, or to a document that must not see names that other documents add.
/// </para>
/// <para>
/// The table is never frozen by the library when it is passed as <c>XmlReaderOptions.NameTable</c>; <see cref="Freeze"/> is the caller's
/// decision. The limit bounds <see cref="Count"/> (the empty string included), as for <see cref="SpanInterningNameTable"/>.
/// </para>
/// </remarks>
public sealed class ConcurrentNameTable : XmlNameTable
{
    private readonly int _maxDistinctNames;
    private readonly uint _seed;
    private readonly object _gate = new();
    private NameTableState _state;
    private int _count;
    private bool _frozen;

    /// <summary>Initializes a new instance of the <see cref="ConcurrentNameTable"/> class.</summary>
    /// <param name="maxDistinctNames">The maximum <see cref="Count"/>, the empty string included; at least one.</param>
    /// <param name="initialCapacity">The number of names the table holds before it first grows; at least one.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxDistinctNames"/> or <paramref name="initialCapacity"/> is less than one.</exception>
    public ConcurrentNameTable(int maxDistinctNames, int initialCapacity = 64)
        : this(maxDistinctNames, initialCapacity, null) { }

    /// <summary>Initializes a new instance of the <see cref="ConcurrentNameTable"/> class; the seed is the test seam for a fixed hash.</summary>
    /// <param name="maxDistinctNames">The maximum <see cref="Count"/>, the empty string included; at least one.</param>
    /// <param name="initialCapacity">The number of names the table holds before it first grows; at least one.</param>
    /// <param name="seed">The hash seed, or <see langword="null"/> for a fresh random seed.</param>
    internal ConcurrentNameTable(int maxDistinctNames, int initialCapacity, uint? seed)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDistinctNames, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(initialCapacity, 1);

        _maxDistinctNames = maxDistinctNames;
        _seed = seed ?? HashSeed.Next();
        var capacity = Math.Min(initialCapacity, maxDistinctNames);
        var strings = new string[capacity];
        var hashes = new int[capacity];
        strings[0] = string.Empty;
        hashes[0] = HashSeed.Fnv1a(ReadOnlySpan<char>.Empty, _seed);
        _state = new NameTableState(strings, hashes, new int[NameTableState.BucketsFor(capacity)]);
        _state.Insert(hashes[0], 0);
        _count = 1;
    }

    internal uint Seed => _seed;

    /// <inheritdoc />
    public override int Count => Volatile.Read(ref _count);

    /// <inheritdoc />
    public override bool IsFrozen => Volatile.Read(ref _frozen);

    /// <inheritdoc />
    public override XmlNameTableStatus TryIntern(ReadOnlySpan<char> text, out XmlSymbol symbol)
    {
        var hash = HashSeed.Fnv1a(text, _seed);
        if (Volatile.Read(ref _state).Find(text, hash, Volatile.Read(ref _count), out symbol))
        {
            return XmlNameTableStatus.Ok;
        }

        lock (_gate)
        {
            // A writer may have interned the name since the lock-free lookup.
            if (_state.Find(text, hash, _count, out symbol))
            {
                return XmlNameTableStatus.Ok;
            }

            symbol = default;
            if (_frozen)
            {
                return XmlNameTableStatus.Frozen;
            }

            if (_count >= _maxDistinctNames)
            {
                return XmlNameTableStatus.LimitExceeded;
            }

            var index = _count;
            var state = Prepare(index);
            state.Strings[index] = text.ToString();
            state.Hashes[index] = hash;
            Volatile.Write(ref _count, index + 1);
            state.Insert(hash, index);
            symbol = new XmlSymbol(index);
            return XmlNameTableStatus.Ok;
        }
    }

    /// <inheritdoc />
    public override bool TryGet(ReadOnlySpan<char> text, out XmlSymbol symbol) =>
        Volatile.Read(ref _state).Find(text, HashSeed.Fnv1a(text, _seed), Volatile.Read(ref _count), out symbol);

    /// <inheritdoc />
    public override string GetString(XmlSymbol symbol)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(symbol.Value, Count - 1);
        return Volatile.Read(ref _state).Strings[symbol.Value];
    }

    /// <inheritdoc />
    public override bool TryGetString(XmlSymbol symbol, out string? text)
    {
        if (symbol.Value < Count)
        {
            text = Volatile.Read(ref _state).Strings[symbol.Value];
            return true;
        }

        text = null;
        return false;
    }

    /// <inheritdoc />
    public override void Freeze()
    {
        lock (_gate)
        {
            _frozen = true;
        }
    }

    /// <summary>Gets a frozen table over the names that exist now: it keeps their symbols, reads without a lock, and never sees a name that is interned later.</summary>
    /// <returns>The snapshot; its <see cref="XmlNameTable.IsFrozen"/> is <see langword="true"/> and <see cref="XmlNameTable.Freeze"/> does nothing.</returns>
    public XmlNameTable Snapshot()
    {
        lock (_gate)
        {
            return new NameTableSnapshot(_state, _count, _seed);
        }
    }

    // Makes room for the symbol with the given index: the arrays double up to the limit, the buckets keep a load of at most one half.
    // The caller holds the lock.
    private NameTableState Prepare(int index)
    {
        var state = _state;
        var strings = state.Strings;
        var hashes = state.Hashes;
        var buckets = state.Buckets;
        var changed = false;
        if (index == strings.Length)
        {
            var size = (int)Math.Min((long)strings.Length * 2, _maxDistinctNames);
            Array.Resize(ref strings, size);
            Array.Resize(ref hashes, size);
            changed = true;
        }

        if ((index + 1L) * 2 > buckets.Length && buckets.Length < NameTableState.MaxBuckets)
        {
            buckets = new int[buckets.Length * 2];
            changed = true;
        }

        if (!changed)
        {
            return state;
        }

        var grown = new NameTableState(strings, hashes, buckets);
        if (!ReferenceEquals(buckets, state.Buckets))
        {
            for (var i = 0; i < index; i++)
            {
                grown.Insert(hashes[i], i);
            }
        }

        Volatile.Write(ref _state, grown);
        return grown;
    }
}
