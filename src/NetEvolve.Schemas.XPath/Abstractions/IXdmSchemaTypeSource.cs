namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A schema provider that also describes its complex types; <see cref="IXPathSchemaProvider"/> implements it optionally.</summary>
internal interface IXdmSchemaTypeSource
{
    /// <summary>Looks up a named complex type.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="view">The type.</param>
    /// <returns><see langword="true"/> when the provider defines a complex type of that name.</returns>
    bool TryGetComplexType(in XPathQName name, out IXdmComplexTypeView? view);
}
