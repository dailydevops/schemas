namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A read-only view of a simple type that a schema defines; the host supplies it through <see cref="IXPathSchemaProvider"/>.</summary>
/// <remarks>
/// No schema component type leaks into the XPath API. A type of the <see cref="XPathSchemaTypeVariety.Atomic"/> variety is usable in
/// <c>cast as</c>, <c>castable as</c>, <c>instance of</c>, and as a constructor function; list and union types are not yet (XPST0051).
/// </remarks>
public interface IXPathSchemaType
{
    /// <summary>Gets the expanded name of the type.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the variety of the type.</summary>
    XPathSchemaTypeVariety Variety { get; }

    /// <summary>Gets the expanded name of the base type: a built-in type of the XML Schema namespace, or another type of the provider.</summary>
    XPathQName BaseTypeName { get; }

    /// <summary>Determines whether a lexical form is valid for the type, with the whitespace of the type applied and every facet checked.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="normalized">The lexical form after whitespace normalization; it is the lexical form of the value when this method returns <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the lexical form is valid.</returns>
    bool TryValidate(string lexical, out string normalized);
}
