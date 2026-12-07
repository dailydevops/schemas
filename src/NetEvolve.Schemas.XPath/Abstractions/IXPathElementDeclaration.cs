namespace NetEvolve.Schemas.XPath.Abstractions;

using NetEvolve.Schemas.XPath.Api;

/// <summary>A read-only view of a global element declaration that a schema defines; the host supplies it through <see cref="IXPathSchemaProvider"/>.</summary>
/// <remarks>
/// <c>schema-element(N)</c> matches an element named N or named by a member of the substitution group of N, whose annotated type is
/// the declared type of N or derived from it. Limitation: the type check compares the annotation with a built-in type or an atomic type
/// of the provider; a declared type the engine cannot resolve (for example a complex type) is not compared, and the derivation blocks
/// of the declaration (<c>block="extension"</c> and <c>block="restriction"</c>) are not evaluated.
/// </remarks>
public interface IXPathElementDeclaration
{
    /// <summary>Gets the expanded name of the element.</summary>
    XPathQName Name { get; }

    /// <summary>Gets the expanded name of the declared type.</summary>
    XPathQName TypeName { get; }

    /// <summary>Gets a value indicating whether the element is nillable.</summary>
    bool IsNillable { get; }

    /// <summary>Gets the name of the substitution group head this element declares itself a member of, <see langword="null"/> for none.</summary>
    XPathQName? SubstitutionGroupHead { get; }

    /// <summary>Gets a value indicating whether the declaration blocks substitution, so that no other element can stand in for it.</summary>
    bool BlocksSubstitution { get; }
}
