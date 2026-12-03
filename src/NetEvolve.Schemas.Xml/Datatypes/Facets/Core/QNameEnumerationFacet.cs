namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.QNames;

/// <summary>
/// The <c>enumeration</c> facet of <c>QName</c>, <c>NOTATION</c>, and the types derived from them (XSD 1.1 Part 2, sections 3.3.18, 3.3.19, and 4.3.5):
/// a value satisfies it when its namespace name and local name equal those of a listed value. The prefix is not part of the value.
/// </summary>
/// <remarks>
/// The registered descriptors of the two families check the lexical form only, because a prefix needs the namespace declarations in scope,
/// so this facet is a value facet over <see cref="XsdQName"/> that the caller evaluates after resolving the prefix of the value
/// (<see cref="XsdQName.Parse"/>); the descriptors do not apply it. Limitation: <c>NOTATION</c> shares the value type, so a listed notation
/// name is not checked against declared notations here (XSD-14).
/// </remarks>
public sealed class QNameEnumerationFacet : IValueFacet<XsdQName>
{
    private readonly XsdQName[] _values;

    /// <summary>Initializes a new instance of the <see cref="QNameEnumerationFacet"/> class.</summary>
    /// <param name="values">The listed values, resolved with the namespace declarations in scope at the facet.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="values"/> is <see langword="null"/>.</exception>
    public QNameEnumerationFacet(IReadOnlyList<XsdQName> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        _values = new XsdQName[values.Count];
        for (var i = 0; i < _values.Length; i++)
        {
            _values[i] = values[i];
        }
    }

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.Enumeration;

    /// <inheritdoc />
    public bool IsSatisfiedBy(in XsdQName value)
    {
        for (var i = 0; i < _values.Length; i++)
        {
            if (_values[i].Equals(value))
            {
                return true;
            }
        }

        return false;
    }
}
