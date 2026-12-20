namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>A facet that stands for several facets and reports which of them failed.</summary>
/// <typeparam name="TValue">The value type the facet checks.</typeparam>
internal interface IFusedFacet<TValue> : IValueFacet<TValue>
{
    /// <summary>Gets the kind of the facet that rejects <paramref name="value"/>.</summary>
    /// <param name="value">A value the facet rejects.</param>
    /// <returns>The kind of the first facet, in list order, that rejects it.</returns>
    FacetKind FailedKind(in TValue value);
}
