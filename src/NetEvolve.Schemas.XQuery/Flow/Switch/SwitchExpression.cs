namespace NetEvolve.Schemas.XQuery.Flow.Switch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A switch expression (XQuery 3.0, section 3.16): <c>switch (E) (case O+ return R)+ default return R</c>.</summary>
internal sealed class SwitchExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="SwitchExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">The operand, evaluated once.</param>
    /// <param name="clauses">The case clauses in source order, at least one.</param>
    /// <param name="defaultResult">The return expression of the default clause.</param>
    public SwitchExpression(
        SourceSpan location,
        Expression operand,
        IReadOnlyList<SwitchClause> clauses,
        Expression defaultResult
    )
        : base(location)
    {
        Operand = operand;
        Clauses = clauses;
        DefaultResult = defaultResult;
    }

    /// <summary>Gets the operand.</summary>
    public Expression Operand { get; }

    /// <summary>Gets the case clauses in source order.</summary>
    public IReadOnlyList<SwitchClause> Clauses { get; }

    /// <summary>Gets the return expression of the default clause.</summary>
    public Expression DefaultResult { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [Operand];
            foreach (var clause in Clauses)
            {
                foreach (var operand in clause.Operands)
                {
                    children.Add(operand);
                }

                children.Add(clause.Result);
            }

            children.Add(DefaultResult);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
