namespace NetEvolve.Schemas.Xml.Datatypes.Duration;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>The shape restriction of <c>yearMonthDuration</c> and <c>dayTimeDuration</c>, which XSD defines as a pattern over the duration lexical space.</summary>
public sealed class DurationShapeFacet : ILexicalFacet
{
    /// <summary>Initializes a new instance of the <see cref="DurationShapeFacet"/> class.</summary>
    /// <param name="shape">The lexical space that the facet allows.</param>
    public DurationShapeFacet(DurationKind shape) => Shape = shape;

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.Pattern;

    /// <summary>Gets the lexical space that the facet allows.</summary>
    public DurationKind Shape { get; }

    /// <inheritdoc />
    public bool IsSatisfiedBy(ReadOnlySpan<char> lexical) =>
        DurationLexical.Scan(lexical, Shape, out _, out _) == DatatypeError.None;
}
