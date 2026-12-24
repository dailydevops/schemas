namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Castable as expression with a choice, enumeration, record, map, or array type as the target (XPath 4.0, production CastableExpr).</summary>
internal sealed class TypedCastableExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="TypedCastableExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">Gets the operand.</param>
    /// <param name="target">Gets the target type.</param>
    /// <param name="allowsEmpty">Gets a value indicating whether the optional <c>?</c> is present.</param>
    public TypedCastableExpression(SourceSpan location, Expression operand, ItemType target, bool allowsEmpty)
        : base(location)
    {
        Operand = operand;
        Target = target;
        AllowsEmpty = allowsEmpty;
    }

    /// <summary>Gets the operand.</summary>
    public Expression Operand { get; }

    /// <summary>Gets the target type.</summary>
    public ItemType Target { get; }

    /// <summary>Gets a value indicating whether the optional <c>?</c> is present.</summary>
    public bool AllowsEmpty { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Operand, Target];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitTypedCastableExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitTypedCastableExpression(this);
}
