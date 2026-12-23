namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>The <c>but with</c> operator, <c>left but with right</c> (production ButWithExpr, XPath 4.0).</summary>
internal sealed class ButWithExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="ButWithExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="left">The map whose entries are replaced.</param>
    /// <param name="right">The map whose entries replace those of the left one.</param>
    public ButWithExpression(SourceSpan location, Expression left, Expression right)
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
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitButWithExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitButWithExpression(this);
}
