namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>(A | B)</c> (production ChoiceItemType, XPath 4.0): an item type with two or more alternatives.</summary>
internal sealed class ChoiceItemType : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="ChoiceItemType"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="alternatives">The alternatives, in the order written.</param>
    public ChoiceItemType(SourceSpan location, IReadOnlyList<ItemType> alternatives)
        : base(location) => Alternatives = NodeList.Copy(alternatives);

    /// <summary>Gets the alternatives.</summary>
    public IReadOnlyList<ItemType> Alternatives { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            children.AddRange(Alternatives);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitChoiceItemType(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitChoiceItemType(this);
}
