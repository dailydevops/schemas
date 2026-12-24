namespace NetEvolve.Schemas.XQuery.Flow.Pragma;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>An extension expression (XQuery 1.0, section 3.14): one or more pragmas and the expression they enclose, <c>(# name content #) { E }</c>.</summary>
internal sealed class PragmaExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="PragmaExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="pragmas">The pragmas in source order, at least one.</param>
    /// <param name="operand">The enclosed expression.</param>
    public PragmaExpression(SourceSpan location, IReadOnlyList<PragmaName> pragmas, Expression operand)
        : base(location)
    {
        Pragmas = pragmas;
        Operand = operand;
    }

    /// <summary>Gets the names of the pragmas in source order.</summary>
    public IReadOnlyList<PragmaName> Pragmas { get; }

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
