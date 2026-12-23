namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>Coerce as expression (XPath 4.0, production CoerceExpr).</summary>
internal sealed class CoerceExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="CoerceExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">Gets the operand.</param>
    /// <param name="type">Gets the type.</param>
    public CoerceExpression(SourceSpan location, Expression operand, SequenceType type)
        : base(location)
    {
        Operand = operand;
        Type = type;
    }

    /// <summary>Gets the operand.</summary>
    public Expression Operand { get; }

    /// <summary>Gets the type.</summary>
    public SequenceType Type { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Operand, Type];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitCoerceExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitCoerceExpression(this);
}
