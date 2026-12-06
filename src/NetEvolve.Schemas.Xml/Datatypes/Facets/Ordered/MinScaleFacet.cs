namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

/// <summary>
/// The <c>minScale</c> facet of <c>xs:precisionDecimal</c> (W3C note, "minScale"): the scale of a finite value is at least the given
/// integer. NaN and the infinities have no scale and pass.
/// </summary>
public sealed class MinScaleFacet : IValueFacet<XsdPrecisionDecimal>
{
    /// <summary>Initializes a new instance of the <see cref="MinScaleFacet"/> class.</summary>
    /// <param name="value">The minimum scale.</param>
    public MinScaleFacet(int value) => Value = value;

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.MinScale;

    /// <summary>Gets the minimum scale.</summary>
    public int Value { get; }

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdPrecisionDecimal value) =>
        value.Kind != XsdPrecisionDecimalKind.Finite || value.Scale >= Value;
}
