namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Simple map expression, <c>left ! right</c> (production SimpleMapExpr, XPath 3.0).</summary>
internal sealed class SimpleMapExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="SimpleMapExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="left">Gets the left.</param>
    /// <param name="right">Gets the right.</param>
    /// <param name="fixedFocus">Whether the right side is evaluated once, with the whole value of the left side as the context value (XPath 4.0, the focus function body).</param>
    public SimpleMapExpression(SourceSpan location, Expression left, Expression right, bool fixedFocus = false)
        : base(location)
    {
        Left = left;
        Right = right;
        FixedFocus = fixedFocus;
    }

    /// <summary>Gets a value indicating whether the right side is evaluated once, with the whole value of the left side as the context value.</summary>
    internal bool FixedFocus { get; }

    /// <summary>Gets the left.</summary>
    public Expression Left { get; }

    /// <summary>Gets the right.</summary>
    public Expression Right { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Left, Right];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitSimpleMapExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitSimpleMapExpression(this);
}
