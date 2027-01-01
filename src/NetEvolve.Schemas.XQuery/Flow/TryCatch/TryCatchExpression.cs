namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A try/catch expression (XQuery 3.0, section 3.15, and 4.0): <c>try { E } catch N { R } ... finally { F }</c>.</summary>
internal sealed class TryCatchExpression : Expression, IResultOperands
{
    /// <summary>Initializes a new instance of the <see cref="TryCatchExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="target">The expression of the try clause.</param>
    /// <param name="catches">The catch clauses in source order; none only with a finally clause.</param>
    /// <param name="finally">The expression of the finally clause, or <see langword="null"/>.</param>
    public TryCatchExpression(
        SourceSpan location,
        Expression target,
        IReadOnlyList<CatchClause> catches,
        Expression? @finally = null
    )
        : base(location)
    {
        Target = target;
        Catches = catches;
        Finally = @finally;
    }

    /// <summary>Gets the expression of the try clause.</summary>
    public Expression Target { get; }

    /// <summary>Gets the catch clauses in source order.</summary>
    public IReadOnlyList<CatchClause> Catches { get; }

    /// <summary>Gets the expression of the finally clause, or <see langword="null"/>.</summary>
    public Expression? Finally { get; }

    /// <summary>Gets the expressions of the try clause and of the catch clauses; the result of the finally clause is discarded.</summary>
    public IReadOnlyList<Expression> ResultOperands
    {
        get
        {
            List<Expression> operands = [Target];
            foreach (var clause in Catches)
            {
                operands.Add(clause.Result);
            }

            return operands.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [Target];
            foreach (var clause in Catches)
            {
                children.Add(clause.Result);
            }

            if (Finally is not null)
            {
                children.Add(Finally);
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
