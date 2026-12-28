namespace NetEvolve.Schemas.XQuery.Flow.TryCatch;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A try/catch expression (XQuery 3.0, section 3.15): <c>try { E } catch N { R } ...</c>.</summary>
internal sealed class TryCatchExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="TryCatchExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="target">The expression of the try clause.</param>
    /// <param name="catches">The catch clauses in source order, at least one.</param>
    public TryCatchExpression(SourceSpan location, Expression target, IReadOnlyList<CatchClause> catches)
        : base(location)
    {
        Target = target;
        Catches = catches;
    }

    /// <summary>Gets the expression of the try clause.</summary>
    public Expression Target { get; }

    /// <summary>Gets the catch clauses in source order.</summary>
    public IReadOnlyList<CatchClause> Catches { get; }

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

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
