namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>
/// The namespace declarations before the expression and the expression they apply to (production XPath,
/// <c>DefaultElementNamespaceDecl? (NamespaceDecl ";")* Expr</c>, XPath 4.0). It is always the root of a tree; the
/// compiler applies the declarations to a copy of the static context and compiles the body under it.
/// </summary>
internal sealed class NamespaceDeclarationsExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="NamespaceDeclarationsExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="defaultElementNamespace">
    /// The namespace of <c>declare default element namespace</c>, <see langword="null"/> when there is none; an empty
    /// value declares that unprefixed element names are in no namespace.
    /// </param>
    /// <param name="declarations">The prefix declarations in source order.</param>
    /// <param name="body">The expression.</param>
    public NamespaceDeclarationsExpression(
        SourceSpan location,
        string? defaultElementNamespace,
        IReadOnlyList<NamespaceDeclaration> declarations,
        Expression body
    )
        : base(location)
    {
        DefaultElementNamespace = defaultElementNamespace;
        Declarations = declarations;
        Body = body;
    }

    /// <summary>Gets the namespace of the default element namespace declaration, <see langword="null"/> when absent.</summary>
    public string? DefaultElementNamespace { get; }

    /// <summary>Gets the prefix declarations in source order.</summary>
    public IReadOnlyList<NamespaceDeclaration> Declarations { get; }

    /// <summary>Gets the expression the declarations apply to.</summary>
    public Expression Body { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Body];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitNamespaceDeclarationsExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitNamespaceDeclarationsExpression(this);
}
