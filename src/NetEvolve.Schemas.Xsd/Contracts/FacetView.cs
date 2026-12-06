namespace NetEvolve.Schemas.Xsd.Contracts;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>The public view of a constraining facet of the datatype contract.</summary>
/// <remarks>
/// Limitations: the datatype facets keep their value in the value space of the datatype, not as the lexical value of the schema document, so
/// <see cref="Value"/> is empty; <see cref="IsFixed"/> is <see langword="false"/> because the facets do not record whether the schema fixed them.
/// </remarks>
internal sealed class FacetView(FacetKind kind) : IXsdFacetConstraint
{
    public string Name { get; } = XsdFacetName(kind);

    public string Value => string.Empty;

    public bool IsFixed => false;

    internal static IReadOnlyList<IXsdFacetConstraint> Of(IReadOnlyList<IFacet> facets)
    {
        if (facets.Count == 0)
        {
            return [];
        }

        var views = new List<IXsdFacetConstraint>(facets.Count);
        for (var i = 0; i < facets.Count; i++)
        {
            views.Add(new FacetView(facets[i].Kind));
        }

        return views;
    }

    // The enumeration names the facet the way the schema document spells it: the first letter in lower case.
    private static string XsdFacetName(FacetKind kind)
    {
        var name = kind.ToString();
        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }
}
