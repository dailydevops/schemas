namespace NetEvolve.Schemas.XQuery.Flow.Typeswitch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// A typeswitch expression (XQuery 1.0, section 3.12.2): <c>typeswitch (E) case $v as T return R ... default $d return R</c>. XQuery 4.0 adds the braced form,
/// where the default clause is optional, and a union <c>T1 | T2</c> of sequence types in a case clause.
/// </summary>
internal sealed class TypeswitchExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="TypeswitchExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="operand">The operand, evaluated once.</param>
    /// <param name="cases">The case clauses in source order, at least one.</param>
    /// <param name="defaultVariable">The variable of the default clause, or <see langword="null"/>.</param>
    /// <param name="defaultResult">The return expression of the default clause, <see langword="null"/> when the braced form has none.</param>
    public TypeswitchExpression(
        SourceSpan location,
        Expression operand,
        IReadOnlyList<TypeswitchCase> cases,
        QualifiedName? defaultVariable,
        Expression? defaultResult
    )
        : base(location)
    {
        Operand = operand;
        Cases = cases;
        DefaultVariable = defaultVariable;
        DefaultResult = defaultResult;
    }

    /// <summary>Gets the operand.</summary>
    public Expression Operand { get; }

    /// <summary>Gets the case clauses in source order.</summary>
    public IReadOnlyList<TypeswitchCase> Cases { get; }

    /// <summary>Gets the variable of the default clause, or <see langword="null"/>.</summary>
    public QualifiedName? DefaultVariable { get; }

    /// <summary>Gets the return expression of the default clause, or <see langword="null"/> when the braced form has none.</summary>
    public Expression? DefaultResult { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [Operand];
            foreach (var clause in Cases)
            {
                foreach (var type in clause.Types)
                {
                    children.Add(type);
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
