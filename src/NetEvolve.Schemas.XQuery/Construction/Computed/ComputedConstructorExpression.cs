namespace NetEvolve.Schemas.XQuery.Construction.Computed;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A computed constructor (XQuery 1.0, section 3.7.3): the kind, the name (a literal name or a name expression), and the enclosed content expression.</summary>
internal sealed class ComputedConstructorExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="ComputedConstructorExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="kind">The kind of the constructor.</param>
    /// <param name="literalName">The literal name, or <see langword="null"/> when the constructor has a name expression or no name.</param>
    /// <param name="nameExpression">The name expression, or <see langword="null"/> when the constructor has a literal name or no name.</param>
    /// <param name="content">The content expression, <see langword="null"/> for empty braces.</param>
    public ComputedConstructorExpression(
        SourceSpan location,
        ComputedConstructorKind kind,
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

    /// <summary>Gets the kind of the constructor.</summary>
    public ComputedConstructorKind Kind { get; }

    /// <summary>Gets the literal name, or <see langword="null"/>.</summary>
    public QualifiedName? LiteralName { get; }

    /// <summary>Gets the name expression, or <see langword="null"/>.</summary>
    public Expression? NameExpression { get; }

    /// <summary>Gets the content expression, or <see langword="null"/> when the braces are empty.</summary>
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
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
