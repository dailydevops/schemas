namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A read-only view of a global attribute declaration that a schema defines; the host supplies it through <see cref="IXPathSchemaProvider"/>.</summary>
/// <remarks><c>schema-attribute(N)</c> matches an attribute named N whose annotated type is the declared type or derived from it.</remarks>
public interface IXPathAttributeDeclaration
{
    /// <summary>Gets the expanded name of the attribute.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the expanded name of the declared simple type.</summary>
    XPathQName TypeName { get; }
}
