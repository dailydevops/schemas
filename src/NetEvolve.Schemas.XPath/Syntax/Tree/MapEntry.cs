namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>
/// One entry of a map constructor (production MapConstructorEntry): <c>key : value</c> (XPath 3.1), or under XPath 4.0 a single expression without a
/// colon, whose maps are merged into the result (<see cref="IsMerge"/>).
/// </summary>
internal sealed class MapEntry : SyntaxNode
{
    /// <summary>Initializes a new instance of the <see cref="MapEntry"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="key">Gets the key.</param>
    /// <param name="value">Gets the value.</param>
    public MapEntry(SourceSpan location, Expression key, Expression value)
        : base(location)
    {
        Key = key;
        Value = value;
    }

    /// <summary>Initializes a new instance of the <see cref="MapEntry"/> class for an entry that is a single expression without a colon (XPath 4.0).</summary>
    /// <param name="location">The source location.</param>
    /// <param name="merged">The expression whose items are maps that the constructor merges.</param>
    public MapEntry(SourceSpan location, Expression merged)
        : base(location) => Value = merged;

    /// <summary>Gets the key, <see langword="null"/> for an entry that merges the maps of its expression.</summary>
    public Expression? Key { get; }

    /// <summary>Gets a value indicating whether the entry is a single expression without a colon: <see cref="Value"/> then yields the maps to merge.</summary>
    public bool IsMerge => Key is null;

    /// <summary>Gets the value.</summary>
    public Expression Value { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (Key is not null)
            {
                children.Add(Key);
            }

            children.Add(Value);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitMapEntry(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitMapEntry(this);
}
