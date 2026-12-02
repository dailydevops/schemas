namespace NetEvolve.Schemas.Xml.Datatypes.Contracts;

using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;

/// <summary>A datatype that reports the facets the specification fixes (<c>fixed="true"</c>) on it.</summary>
/// <remarks>
/// A fixed facet cannot be changed by a restriction. The built-in types fix <c>whiteSpace</c> for every family but string
/// (lists included) and <c>fractionDigits</c> for the integer family, whose fixed value is zero.
/// </remarks>
public interface IFixedFacetSource
{
    /// <summary>Gets the facets that the type fixes.</summary>
    FacetKindSet FixedFacets { get; }
}
