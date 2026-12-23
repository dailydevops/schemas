namespace NetEvolve.Schemas.XQuery.Syntax;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A main module (XQuery 1.0, section 4.2): an optional version declaration, the prolog, and the query body.</summary>
internal sealed class XQueryMainModule
{
    /// <summary>Initializes a new instance of the <see cref="XQueryMainModule"/> class.</summary>
    /// <param name="versionDeclaration">The version declaration, <see langword="null"/> when the query has none.</param>
    /// <param name="prolog">The prolog declarations in source order.</param>
    /// <param name="body">The query body.</param>
    public XQueryMainModule(
        VersionDeclaration? versionDeclaration,
        IReadOnlyList<PrologDeclaration> prolog,
        Expression body
    )
    {
        VersionDeclaration = versionDeclaration;
        Prolog = prolog;
        Body = body;
    }

    /// <summary>Gets the version declaration, <see langword="null"/> when the query has none.</summary>
    public VersionDeclaration? VersionDeclaration { get; }

    /// <summary>Gets the prolog declarations in source order; empty until a feature registers a declaration parser.</summary>
    public IReadOnlyList<PrologDeclaration> Prolog { get; }

    /// <summary>Gets the query body, an XPath 2.0 expression that may hold nodes of registered features.</summary>
    public Expression Body { get; }
}
