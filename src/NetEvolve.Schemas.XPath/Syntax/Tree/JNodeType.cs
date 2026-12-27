namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>jnode(...)</c> (production JNodeType, XPath 4.0): a key selector and an optional sequence type of the value.</summary>
internal sealed class JNodeType : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="JNodeType"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="keySelector">The kind of the first argument.</param>
    /// <param name="key">The constant of <see cref="JNodeKeySelector.Constant"/>, a string, numeric, boolean (<c>true()</c>, <c>false()</c>), or QName literal; otherwise <see langword="null"/>.</param>
    /// <param name="valueType">The sequence type that the value has to match; <see langword="null"/> for none.</param>
    public JNodeType(SourceSpan location, JNodeKeySelector keySelector, Expression? key, SequenceType? valueType)
        : base(location)
    {
        KeySelector = keySelector;
        Key = key;
        ValueType = valueType;
    }

    /// <summary>Gets the kind of the first argument.</summary>
    public JNodeKeySelector KeySelector { get; }

    /// <summary>Gets the constant of a constant key selector.</summary>
    public Expression? Key { get; }

    /// <summary>Gets the sequence type that the value has to match.</summary>
    public SequenceType? ValueType { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children =>
        Key is null ? (ValueType is null ? [] : [ValueType]) : (ValueType is null ? [Key] : [Key, ValueType]);

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitJNodeType(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitJNodeType(this);
}
