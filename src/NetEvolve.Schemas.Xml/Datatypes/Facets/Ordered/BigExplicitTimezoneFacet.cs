namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Ordered;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;

/// <summary>The <c>explicitTimezone</c> facet (XSD 1.1 Part 2, section 4.3.14) over <see cref="XsdBigDateTime"/> values.</summary>
/// <remarks>The facet exists in XSD 1.1 only; it is the counterpart of <see cref="ExplicitTimezoneFacet"/> for the descriptors of <see cref="Duration.BigTemporalDatatypes"/>.</remarks>
public sealed class BigExplicitTimezoneFacet : IValueFacet<XsdBigDateTime>
{
    /// <summary>Initializes a new instance of the <see cref="BigExplicitTimezoneFacet"/> class.</summary>
    /// <param name="mode">The value of the facet.</param>
    /// <exception cref="System.ArgumentOutOfRangeException"><paramref name="mode"/> is not a defined value.</exception>
    public BigExplicitTimezoneFacet(ExplicitTimezoneMode mode)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)mode, (int)ExplicitTimezoneMode.Optional);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)mode, (int)ExplicitTimezoneMode.Prohibited);
        Mode = mode;
    }

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.ExplicitTimezone;

    /// <summary>Gets the value of the facet.</summary>
    public ExplicitTimezoneMode Mode { get; }

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdBigDateTime value) =>
        Mode switch
        {
            ExplicitTimezoneMode.Required => value.TimezoneOffsetMinutes.HasValue,
            ExplicitTimezoneMode.Prohibited => !value.TimezoneOffsetMinutes.HasValue,
            _ => true,
        };
}
