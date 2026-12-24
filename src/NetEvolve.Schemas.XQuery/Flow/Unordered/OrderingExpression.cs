namespace NetEvolve.Schemas.XQuery.Flow.Unordered;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>An ordered or unordered expression (XQuery 1.0, section 3.13): <c>ordered { E }</c> or <c>unordered { E }</c>.</summary>
internal sealed class OrderingExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="OrderingExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="ordered"><see langword="true"/> for <c>ordered</c>, <see langword="false"/> for <c>unordered</c>.</param>
    /// <param name="operand">The enclosed expression.</param>
    public OrderingExpression(SourceSpan location, bool ordered, Expression operand)
        : base(location)
    {
        Ordered = ordered;
        Operand = operand;
    }

    /// <summary>Gets a value indicating whether the expression is <c>ordered</c> rather than <c>unordered</c>.</summary>
    public bool Ordered { get; }

    /// <summary>Gets the enclosed expression.</summary>
    public Expression Operand { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Operand];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
