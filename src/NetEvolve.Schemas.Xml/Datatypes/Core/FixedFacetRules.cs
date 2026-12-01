namespace NetEvolve.Schemas.Xml.Datatypes.Core;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;

/// <summary>The facets that the specification fixes on the built-in types.</summary>
internal static class FixedFacetRules
{
    /// <summary>The facets of an atomic type: <c>whiteSpace</c> unless the family is string or the type has no family, and <c>fractionDigits</c> for the integer family.</summary>
    internal static FacetKindSet ForAtomic(IDatatypeDescriptor type, bool integerFamily)
    {
        var root = type;
        while (root.BaseType is { } parent)
        {
            root = parent;
        }

        var fixedFacets = default(FacetKindSet);
        if (root.Name is not ("string" or "anySimpleType" or "anyAtomicType"))
        {
            fixedFacets = fixedFacets.With(FacetKind.WhiteSpace);
        }

        return integerFamily ? fixedFacets.With(FacetKind.FractionDigits) : fixedFacets;
    }

    /// <summary>The facets of a list type: <c>whiteSpace</c>, which always collapses.</summary>
    internal static FacetKindSet ForList() => default(FacetKindSet).With(FacetKind.WhiteSpace);
}
