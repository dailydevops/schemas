namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>
/// One <c>$name in expr</c> clause (productions SimpleForClause and QuantifiedExpr). Under XPath 4.0 the variable can declare a type
/// (<c>$name as T</c>) and a <see langword="for"/> binding a position variable (<c>at $pos</c>).
/// </summary>
internal sealed class VariableBinding : SyntaxNode
{
    /// <summary>Initializes a new instance of the <see cref="VariableBinding"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">Gets the name.</param>
    /// <param name="source">Gets the source.</param>
    /// <param name="type">Gets the declared type of the variable, or <see langword="null"/> (XPath 4.0).</param>
    /// <param name="position">Gets the position variable, or <see langword="null"/> (XPath 4.0, <see langword="for"/> only).</param>
    public VariableBinding(
        SourceSpan location,
        QualifiedName name,
        Expression source,
        SequenceType? type = null,
        QualifiedName? position = null
    )
        : base(location)
    {
        Name = name;
        Source = source;
        Type = type;
        Position = position;
    }

    /// <summary>Gets the name.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the source.</summary>
    public Expression Source { get; }

    /// <summary>Gets the declared type of the variable, or <see langword="null"/> when none is declared.</summary>
    /// <remarks>For a <see langword="for"/> or quantified binding the type applies to each item; for a <see langword="let"/> binding to the whole value.</remarks>
    public SequenceType? Type { get; }

    /// <summary>Gets the position variable, or <see langword="null"/> when none is declared.</summary>
    public QualifiedName? Position { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [Name, Source];
            if (Type is not null)
            {
                children.Add(Type);
            }

            if (Position is not null)
            {
                children.Add(Position);
            }

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitVariableBinding(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitVariableBinding(this);
}
