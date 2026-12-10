namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>The <c>otherwise</c> operator, <c>left otherwise right</c> (production OtherwiseExpr, XPath 4.0).</summary>
internal sealed class OtherwiseExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="OtherwiseExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="left">The operand whose value is the result unless it is empty.</param>
    /// <param name="right">The operand evaluated only when the left one is empty.</param>
    public OtherwiseExpression(SourceSpan location, Expression left, Expression right)
        : base(location)
    {
        Left = left;
        Right = right;
    }

    /// <summary>Gets the left operand.</summary>
    public Expression Left { get; }

    /// <summary>Gets the right operand.</summary>
    public Expression Right { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Left, Right];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitOtherwiseExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitOtherwiseExpression(this);
}
