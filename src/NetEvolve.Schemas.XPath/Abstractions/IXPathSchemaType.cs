namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A read-only view of a simple type that a schema defines; the host supplies it through <see cref="IXPathSchemaProvider"/>.</summary>
/// <remarks>
/// No schema component type leaks into the XPath API. A type of the <see cref="XPathSchemaTypeVariety.Atomic"/> variety is usable in
/// <c>cast as</c>, <c>castable as</c>, <c>instance of</c>, and as a constructor function. A list or union type is usable in
/// <c>cast as</c>, <c>castable as</c>, and <c>instance of</c>, provided that every type it names through <see cref="ItemTypeName"/> or
/// <see cref="MemberTypeNames"/> is in scope too; otherwise the name is XPST0051. Limitation: a list or union type has no constructor function.
/// </remarks>
public interface IXPathSchemaType
{
    /// <summary>Gets the expanded name of the type.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the variety of the type.</summary>
    XPathSchemaTypeVariety Variety { get; }

    /// <summary>Gets the expanded name of the base type: a built-in type of the XML Schema namespace, or another type of the provider.</summary>
    XPathQName BaseTypeName { get; }

    /// <summary>Gets the expanded name of the item type of a list type: a built-in atomic type, or an atomic or union type of the provider.</summary>
    /// <value>The name for the <see cref="XPathSchemaTypeVariety.List"/> variety, <see langword="null"/> for every other variety.</value>
    XPathQName? ItemTypeName { get; }

    /// <summary>Gets the expanded names of the member types of a union type, in the order of the declaration; the order decides which member a cast uses.</summary>
    /// <value>The names for the <see cref="XPathSchemaTypeVariety.Union"/> variety, empty for every other variety.</value>
    IReadOnlyList<XPathQName> MemberTypeNames { get; }

    /// <summary>Determines whether a lexical form is valid for the type, with the whitespace of the type applied and every facet checked.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="normalized">The lexical form after whitespace normalization; it is the lexical form of the value when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the lexical form is valid.</returns>
    bool TryValidate(string lexical, out string normalized);
}
