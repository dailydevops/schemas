namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>QName literal or marked name, <c>#EQName</c> (productions QNameLiteral and MarkedNCName, XPath 4.0).</summary>
internal sealed class QNameLiteral : Expression
{
    /// <summary>Initializes a new instance of the <see cref="QNameLiteral"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">Gets the name; a prefix stays unresolved until the expression is lowered.</param>
    public QNameLiteral(SourceSpan location, QualifiedName name)
        : base(location) => Name = name;

    /// <summary>Gets the name.</summary>
    public QualifiedName Name { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Name];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitQNameLiteral(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitQNameLiteral(this);
}
