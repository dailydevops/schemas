namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>
/// One entry of a map constructor (production MapConstructorEntry): <c>key : value</c> (XPath 3.1), or, under XPath 4.0, an expression
/// without a value whose maps and JNodes give the entries.
/// </summary>
internal sealed class MapEntry : SyntaxNode
{
    /// <summary>Initializes a new instance of the <see cref="MapEntry"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="key">The key, or the expression whose maps and JNodes give the entries when there is no value.</param>
    /// <param name="value">The value; <see langword="null"/> for an entry that is an expression of maps and JNodes (XPath 4.0).</param>
    public MapEntry(SourceSpan location, Expression key, Expression? value)
        : base(location)
    {
        Key = key;
        Value = value;
    }

    /// <summary>Gets the key, or the expression of an entry without a value.</summary>
    public Expression Key { get; }

    /// <summary>Gets the value; <see langword="null"/> for an entry without a value, which is an expression of maps and JNodes.</summary>
    public Expression? Value { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            children.Add(Key);
            if (Value is not null)
            {
                children.Add(Value);
            }

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitMapEntry(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitMapEntry(this);
}
