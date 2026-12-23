namespace NetEvolve.Schemas.XQuery.Flwor.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A FLWOR expression (XQuery 1.0, section 3.8): the clauses in source order and the return expression.</summary>
internal sealed class FlworExpression : Expression
{
    private readonly IReadOnlyList<FlworCoreClause> _clauses;
    private readonly int _start;

    /// <summary>Initializes a new instance of the <see cref="FlworExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="clauses">The clauses in source order; a clause with several bindings is split.</param>
    /// <param name="return">The return expression.</param>
    public FlworExpression(SourceSpan location, IReadOnlyList<FlworCoreClause> clauses, Expression @return)
        : base(location)
    {
        var flat = new List<FlworCoreClause>(clauses.Count);
        foreach (var clause in clauses)
        {
            clause.Flatten(flat);
        }

        _clauses = flat;
        Return = @return;
    }

    private FlworExpression(FlworExpression whole, int start)
        : base(whole.Location)
    {
        _clauses = whole._clauses;
        _start = start;
        Return = whole.Return;
    }

    /// <summary>Gets the number of clauses.</summary>
    public int ClauseCount => _clauses.Count - _start;

    /// <summary>Gets the clauses before the first one of this expression, in source order.</summary>
    public IReadOnlyList<FlworCoreClause> Preceding
    {
        get
        {
            var preceding = new List<FlworCoreClause>(_start);
            for (var i = 0; i < _start; i++)
            {
                preceding.Add(_clauses[i]);
            }

            return preceding;
        }
    }

    /// <summary>Gets the first clause.</summary>
    public FlworCoreClause First => _clauses[_start];

    /// <summary>Gets the return expression.</summary>
    public Expression Return { get; }

    /// <summary>Gets the clauses in source order.</summary>
    public IEnumerable<FlworCoreClause> Clauses
    {
        get
        {
            for (var i = _start; i < _clauses.Count; i++)
            {
                yield return _clauses[i];
            }
        }
    }

    /// <summary>Gets the expression for the clauses after the first one, which shares the clauses of this one; the lowering recurses through it one clause at a time, so the depth limit counts the clauses.</summary>
    /// <returns>The expression, or <see langword="null"/> when the first clause is the last.</returns>
    public FlworExpression? Rest() => _start + 1 < _clauses.Count ? new FlworExpression(this, _start + 1) : null;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            foreach (var clause in Clauses)
            {
                children.AddRange(clause.Nodes);
            }

            children.Add(Return);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
