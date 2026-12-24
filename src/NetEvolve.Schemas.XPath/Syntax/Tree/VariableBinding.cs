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
    /// <param name="kind">Gets the kind of a <see langword="for"/> binding, or <see langword="null"/> for the items of a sequence (XPath 4.0).</param>
    /// <param name="valueName">Gets the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</param>
    /// <param name="valueType">Gets the declared type of the value variable, or <see langword="null"/>.</param>
    /// <param name="valuePosition">Gets the position variable of the value variable, or <see langword="null"/>.</param>
    public VariableBinding(
        SourceSpan location,
        QualifiedName name,
        Expression source,
        SequenceType? type = null,
        QualifiedName? position = null,
        ForBindingKind? kind = null,
        QualifiedName? valueName = null,
        SequenceType? valueType = null,
        QualifiedName? valuePosition = null
    )
        : base(location)
    {
        Kind = kind;
        ValueName = valueName;
        ValueType = valueType;
        ValuePosition = valuePosition;
        Name = name;
        Source = source;
        Type = type;
        Position = position;
    }

    /// <summary>Gets the name; for a <see cref="ForBindingKind.Value"/> binding the value variable, for a <see cref="ForBindingKind.KeyValue"/> binding the key variable.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the kind of a <see langword="for"/> binding, or <see langword="null"/> for the items of a sequence (XPath 4.0).</summary>
    public ForBindingKind? Kind { get; }

    /// <summary>Gets the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</summary>
    public QualifiedName? ValueName { get; }

    /// <summary>Gets the declared type of the value variable of a <see cref="ForBindingKind.KeyValue"/> binding, or <see langword="null"/>.</summary>
    public SequenceType? ValueType { get; }

    /// <summary>Gets the position variable that follows the value variable, or <see langword="null"/>.</summary>
    public QualifiedName? ValuePosition { get; }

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

            if (ValueName is not null)
            {
                children.Add(ValueName);
            }

            if (ValueType is not null)
            {
                children.Add(ValueType);
            }

            if (ValuePosition is not null)
            {
                children.Add(ValuePosition);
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
