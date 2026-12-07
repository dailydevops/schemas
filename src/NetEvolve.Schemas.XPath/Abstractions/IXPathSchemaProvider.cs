namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;

/// <summary>Resolves the schema definitions that are in scope of an expression (schema-aware processing); the host registers it with <see cref="XPathStaticContext.Builder.WithSchemaProvider"/>.</summary>
/// <remarks>
/// Without a provider only the built-in types are in scope. The provider is read while an expression is compiled, so it is thread-safe
/// and returns the same answer for the same name for as long as the static context lives.
/// </remarks>
public interface IXPathSchemaProvider
{
    /// <summary>Looks up a simple type definition.</summary>
    /// <param name="name">The expanded name of the type.</param>
    /// <param name="type">The type, <see langword="null"/> when the provider defines no simple type of that name.</param>
    /// <returns><see langword="true"/> when the type exists.</returns>
    bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type);

    /// <summary>Looks up a global element declaration.</summary>
    /// <param name="name">The expanded name of the element.</param>
    /// <param name="declaration">The declaration, <see langword="null"/> when the provider declares no element of that name.</param>
    /// <returns><see langword="true"/> when the declaration exists.</returns>
    bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration);

    /// <summary>Looks up a global attribute declaration.</summary>
    /// <param name="name">The expanded name of the attribute.</param>
    /// <param name="declaration">The declaration, <see langword="null"/> when the provider declares no attribute of that name.</param>
    /// <returns><see langword="true"/> when the declaration exists.</returns>
    bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration);
}
