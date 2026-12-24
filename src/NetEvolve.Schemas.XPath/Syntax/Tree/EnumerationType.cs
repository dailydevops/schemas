namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>enum("a", "b")</c> (production EnumerationType, XPath 4.0): the strings that are listed.</summary>
internal sealed class EnumerationType : ItemType
{
    private readonly string[] _values;

    /// <summary>Initializes a new instance of the <see cref="EnumerationType"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="values">The enumerated strings, in the order written.</param>
    public EnumerationType(SourceSpan location, IReadOnlyList<string> values)
        : base(location) => _values = [.. values];

    /// <summary>Gets the enumerated strings.</summary>
    public IReadOnlyList<string> Values => _values;

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitEnumerationType(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitEnumerationType(this);
}
