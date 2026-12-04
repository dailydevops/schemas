namespace NetEvolve.Schemas.Xml.Text.NameTable;

using System;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// A frozen view of the first symbols of a <see cref="ConcurrentNameTable"/>: it keeps the symbols of the table, reads without a lock, and
/// never sees a name that the table interned later.
/// </summary>
internal sealed class NameTableSnapshot : XmlNameTable
{
    private readonly NameTableState _state;
    private readonly int _count;
    private readonly uint _seed;

    internal NameTableSnapshot(NameTableState state, int count, uint seed)
    {
        _seed = seed;
        _state = state;
        _count = count;
    }

    internal uint Seed => _seed;

    /// <inheritdoc />
    public override int Count => _count;

    /// <inheritdoc />
    public override bool IsFrozen => true;

    /// <inheritdoc />
    public override XmlNameTableStatus TryIntern(ReadOnlySpan<char> text, out XmlSymbol symbol) =>
        TryGet(text, out symbol) ? XmlNameTableStatus.Ok : XmlNameTableStatus.Frozen;

    /// <inheritdoc />
    public override bool TryGet(ReadOnlySpan<char> text, out XmlSymbol symbol) =>
        _state.Find(text, HashSeed.Fnv1a(text, _seed), _count, out symbol);

    /// <inheritdoc />
    public override string GetString(XmlSymbol symbol)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(symbol.Value, _count - 1);
        return _state.Strings[symbol.Value];
    }

    /// <inheritdoc />
    public override bool TryGetString(XmlSymbol symbol, out string? text)
    {
        if (symbol.Value < _count)
        {
            text = _state.Strings[symbol.Value];
            return true;
        }

        text = null;
        return false;
    }

    /// <inheritdoc />
    public override void Freeze() { }
}
