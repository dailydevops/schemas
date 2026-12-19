namespace NetEvolve.Schemas.Xml.Datatypes.Numeric;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;

/// <summary>An inclusive bound of the value space of an integer type: the <c>minInclusive</c> or <c>maxInclusive</c> facet.</summary>
public sealed class IntegerBound : IFoldableBound<XsdInteger>
{
    private readonly BigInteger _bound;
    private readonly long _small;
    private readonly bool _fitsLong;

    internal IntegerBound(FacetKind kind, BigInteger bound)
    {
        Kind = kind;
        _bound = bound;
        _fitsLong = bound >= long.MinValue && bound <= long.MaxValue;
        _small = _fitsLong ? (long)bound : 0;
    }

    /// <inheritdoc />
    public FacetKind Kind { get; }

    /// <summary>Gets the bound.</summary>
    public XsdInteger Value => new(_bound);

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdInteger value)
    {
        var min = Kind == FacetKind.MinInclusive;
        if (value.TryGetInt64(out var small))
        {
            // A value inside long against a bound beyond long is decided by the bound's sign.
            return _fitsLong ? (min ? small >= _small : small <= _small)
                : min ? _bound.Sign < 0
                : _bound.Sign > 0;
        }

        return min ? value.Value >= _bound : value.Value <= _bound;
    }

    bool IFoldableBound<XsdInteger>.IsImpliedBy(IValueFacet<XsdInteger> other) =>
        other is IntegerBound bound
        && bound.Kind == Kind
        && (Kind == FacetKind.MinInclusive ? bound._bound >= _bound : bound._bound <= _bound);
}
