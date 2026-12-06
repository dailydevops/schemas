namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

/// <summary>
/// The <c>maxScale</c> facet of <c>xs:precisionDecimal</c> (W3C note, "maxScale"): the scale of a finite value is at most the given
/// integer; a negative value restricts the type to multiples of a power of ten. NaN and the infinities have no scale and pass.
/// </summary>
public sealed class MaxScaleFacet : IValueFacet<XsdPrecisionDecimal>
{
    /// <summary>Initializes a new instance of the <see cref="MaxScaleFacet"/> class.</summary>
    /// <param name="value">The maximum scale.</param>
    public MaxScaleFacet(int value) => Value = value;

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.MaxScale;

    /// <summary>Gets the maximum scale.</summary>
    public int Value { get; }

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdPrecisionDecimal value) =>
        value.Kind != XsdPrecisionDecimalKind.Finite || value.Scale <= Value;
}
