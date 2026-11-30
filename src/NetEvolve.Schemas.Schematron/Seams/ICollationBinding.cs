namespace NetEvolve.Schemas.Schematron.Seams;

using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// A query binding that knows collations (#1576): it picks the default collation of a scope from the <c>default-collation</c> list
/// of the stylesheet (XSLT 2.0 section 3.6.1) and compiles the expressions of the scope with it. A binding without it knows the
/// codepoint collation only.
/// </summary>
internal interface ICollationBinding : IQueryBinding
{
    /// <summary>Gets the default collation of a scope: the first URI of its list that the binding supports.</summary>
    /// <param name="scope">The scope.</param>
    /// <returns>The collation, or <see langword="null"/> when the scope has no list or the binding supports none of its URIs.</returns>
    XPathCollation? DefaultCollationOf(QueryStaticScope scope);
}
