namespace NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// One <c>declare namespace prefix = "uri"</c> of the declarations before the expression (production NamespaceDecl,
/// XPath 4.0). The default element namespace declaration is kept on <see cref="NamespaceDeclarationsExpression"/>.
/// </summary>
/// <param name="Prefix">The declared prefix.</param>
/// <param name="NamespaceName">The namespace name; empty removes the binding of the prefix.</param>
/// <param name="Location">The source location of the declaration, for the diagnostics of the compilation.</param>
internal sealed record NamespaceDeclaration(string Prefix, string NamespaceName, SourceSpan Location);
