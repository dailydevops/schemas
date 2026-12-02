namespace NetEvolve.Schemas.Xml.Datatypes.Numeric;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;

/// <summary>An inclusive bound of the value space of an integer type: the <c>minInclusive</c> or <c>maxInclusive</c> facet.</summary>
public sealed class IntegerBound : IFoldableBound<XsdInteger>
{
    private readonly BigInteger _bound;

    internal IntegerBound(FacetKind kind, BigInteger bound)
    {
        Kind = kind;
        _bound = bound;
    }

    /// <inheritdoc />
    public FacetKind Kind { get; }

    /// <summary>Gets the bound.</summary>
    public XsdInteger Value => new(_bound);

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdInteger value) =>
        Kind == FacetKind.MinInclusive ? value.Value >= _bound : value.Value <= _bound;

    bool IFoldableBound<XsdInteger>.IsImpliedBy(IValueFacet<XsdInteger> other) =>
        other is IntegerBound bound
        && bound.Kind == Kind
        && (Kind == FacetKind.MinInclusive ? bound._bound >= _bound : bound._bound <= _bound);
}
