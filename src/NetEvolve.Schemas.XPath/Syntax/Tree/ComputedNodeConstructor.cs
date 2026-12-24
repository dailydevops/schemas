namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Computed node constructor, such as <c>element N { E }</c> or <c>text { E }</c> (production ComputedConstructor, XPath 4.0).</summary>
internal sealed class ComputedNodeConstructor : Expression
{
    /// <summary>Initializes a new instance of the <see cref="ComputedNodeConstructor"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="kind">Gets the kind of node that the constructor creates.</param>
    /// <param name="literalName">Gets the name written as a name, or <see langword="null"/> when the constructor has none or computes it.</param>
    /// <param name="nameExpression">Gets the expression that computes the name (a braced expression or a marked name), or <see langword="null"/>.</param>
    /// <param name="content">Gets the content expression, or <see langword="null"/> for empty braces.</param>
    public ComputedNodeConstructor(
        SourceSpan location,
        ComputedNodeKind kind,
        QualifiedName? literalName,
        Expression? nameExpression,
        Expression? content
    )
        : base(location)
    {
        Kind = kind;
        LiteralName = literalName;
        NameExpression = nameExpression;
        Content = content;
    }

    /// <summary>Gets the kind of node that the constructor creates.</summary>
    public ComputedNodeKind Kind { get; }

    /// <summary>Gets the name written as a name, or <see langword="null"/> when the constructor has none or computes it.</summary>
    public QualifiedName? LiteralName { get; }

    /// <summary>Gets the expression that computes the name, or <see langword="null"/>.</summary>
    public Expression? NameExpression { get; }

    /// <summary>Gets the content expression, or <see langword="null"/> for empty braces.</summary>
    public Expression? Content { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (LiteralName is not null)
            {
                children.Add(LiteralName);
            }

            if (NameExpression is not null)
            {
                children.Add(NameExpression);
            }

            if (Content is not null)
            {
                children.Add(Content);
            }

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitComputedNodeConstructor(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitComputedNodeConstructor(this);
}
