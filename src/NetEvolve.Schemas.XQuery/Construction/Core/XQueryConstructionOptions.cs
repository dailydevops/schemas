namespace NetEvolve.Schemas.XQuery.Construction.Core;

/// <summary>
/// The <c>copy-namespaces</c> declaration of the XQuery 1.0 prolog (section 4.9) and its <c>construction</c> declaration (section 4.6) as parameters of the construction sink.
/// </summary>
/// <remarks>The language default is <see cref="Default"/>; the <see langword="default"/> value is <c>no-preserve, no-inherit</c> with construction mode <c>strip</c>.</remarks>
internal readonly struct XQueryConstructionOptions
{
    internal XQueryConstructionOptions(bool preserveNamespaces, bool inheritNamespaces, bool preserveTypes = false)
    {
        PreserveNamespaces = preserveNamespaces;
        InheritNamespaces = inheritNamespaces;
        PreserveTypes = preserveTypes;
    }

    /// <summary>Gets the default of the language: <c>preserve, inherit</c>.</summary>
    internal static XQueryConstructionOptions Default => new(true, true);

    /// <summary>
    /// Gets a value indicating <c>preserve</c> (a copied element keeps the in-scope namespaces of its source) or
    /// <c>no-preserve</c> (it keeps only the namespaces that the names of the element and its attributes need).
    /// </summary>
    internal bool PreserveNamespaces { get; }

    /// <summary>
    /// Gets a value indicating <c>inherit</c> (a copied element that becomes the child of an element takes over the in-scope
    /// namespaces of that parent) or <c>no-inherit</c>.
    /// </summary>
    internal bool InheritNamespaces { get; }

    /// <summary>
    /// Gets a value indicating the construction mode <c>preserve</c>: a copied node keeps its type annotation, so a copied node with a
    /// namespace-sensitive typed value that cannot take its namespace bindings along is the error XQTY0086. Under <c>strip</c>, the default, a copy is untyped.
    /// </summary>
    internal bool PreserveTypes { get; }

    /// <summary>Returns these modes with another construction mode.</summary>
    /// <param name="preserveTypes"><see langword="true"/> for the construction mode <c>preserve</c>.</param>
    /// <returns>The modes.</returns>
    internal XQueryConstructionOptions WithPreservedTypes(bool preserveTypes) =>
        new(PreserveNamespaces, InheritNamespaces, preserveTypes);
}
