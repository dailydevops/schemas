namespace NetEvolve.Schemas.XPath.Xdm.Construction;

/// <summary>
/// The <c>copy-namespaces</c> modes (XQuery 1.0 prolog, section 4.9) as parameters of the construction sink; XPath uses the language default.
/// </summary>
/// <remarks>The language default is <see cref="Default"/>; the <see langword="default"/> value is <c>no-preserve, no-inherit</c>.</remarks>
internal readonly struct NodeConstructionOptions
{
    internal NodeConstructionOptions(bool preserveNamespaces, bool inheritNamespaces)
    {
        PreserveNamespaces = preserveNamespaces;
        InheritNamespaces = inheritNamespaces;
    }

    /// <summary>Gets the default of the language: <c>preserve, inherit</c>.</summary>
    internal static NodeConstructionOptions Default => new(true, true);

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
}
