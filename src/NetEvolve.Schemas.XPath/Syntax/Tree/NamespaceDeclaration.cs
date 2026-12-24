namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// One <c>declare namespace prefix = "uri"</c> of the declarations before the expression (production NamespaceDecl,
/// XPath 4.0). The default element namespace declaration is kept on <see cref="NamespaceDeclarationsExpression"/>.
/// </summary>
internal sealed class NamespaceDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="NamespaceDeclaration"/> class.</summary>
    /// <param name="prefix">The declared prefix.</param>
    /// <param name="namespaceName">The namespace name; empty removes the binding of the prefix.</param>
    /// <param name="location">The source location of the declaration, for the diagnostics of the compilation.</param>
    public NamespaceDeclaration(string prefix, string namespaceName, SourceSpan location)
    {
        Prefix = prefix;
        NamespaceName = namespaceName;
        Location = location;
    }

    /// <summary>Gets the declared prefix.</summary>
    public string Prefix { get; }

    /// <summary>Gets the namespace name; empty removes the binding of the prefix.</summary>
    public string NamespaceName { get; }

    /// <summary>Gets the source location of the declaration.</summary>
    public SourceSpan Location { get; }
}
