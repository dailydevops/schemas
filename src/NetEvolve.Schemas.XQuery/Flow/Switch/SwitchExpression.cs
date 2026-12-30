namespace NetEvolve.Schemas.XQuery.Flow.Switch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// A switch expression (XQuery 3.0, section 3.16, and XQuery 4.0): <c>switch (E?) (case O+ return R)+ default return R</c>, or the braced form
/// <c>switch (E?) { (case O+ return R)+ (default return R)? }</c>.
/// </summary>
internal sealed class SwitchExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="SwitchExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">The operand, evaluated once; <see langword="null"/> when the comparand is omitted (XQuery 4.0), which stands for <c>true()</c>.</param>
    /// <param name="clauses">The case clauses in source order, at least one.</param>
    /// <param name="defaultResult">The return expression of the default clause; <see langword="null"/> when the braced form has none.</param>
    /// <param name="sequenceOperands"><see langword="true"/> when a case operand may hold several items (XQuery 4.0).</param>
    public SwitchExpression(
        SourceSpan location,
        Expression? operand,
        IReadOnlyList<SwitchClause> clauses,
        Expression? defaultResult,
        bool sequenceOperands = false
    )
        : base(location)
    {
        Operand = operand;
        Clauses = clauses;
        DefaultResult = defaultResult;
        SequenceOperands = sequenceOperands;
    }

    /// <summary>Gets the operand, or <see langword="null"/> when the comparand is omitted.</summary>
    public Expression? Operand { get; }

    /// <summary>Gets the case clauses in source order.</summary>
    public IReadOnlyList<SwitchClause> Clauses { get; }

    /// <summary>Gets the return expression of the default clause, or <see langword="null"/> when the braced form has none.</summary>
    public Expression? DefaultResult { get; }

    /// <summary>Gets a value indicating whether a case operand may hold several items, each compared with the comparand (XQuery 4.0).</summary>
    public bool SequenceOperands { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (Operand is not null)
            {
                children.Add(Operand);
            }

            foreach (var clause in Clauses)
            {
                foreach (var operand in clause.Operands)
                {
                    children.Add(operand);
                }

                children.Add(clause.Result);
            }

            if (DefaultResult is not null)
            {
                children.Add(DefaultResult);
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
