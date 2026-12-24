namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>XPath 4.0 union node test, <c>"(" SimpleNodeTest ("|" SimpleNodeTest)* ")"</c> (production UnionNodeTest): a node passes when any operand accepts it.</summary>
internal sealed class UnionNodeTest : NodeTest
{
    /// <summary>Initializes a new instance of the <see cref="UnionNodeTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="alternatives">Gets the operand tests, each a kind test or a name test; never another union.</param>
    public UnionNodeTest(SourceSpan location, IReadOnlyList<NodeTest> alternatives)
        : base(location) => Alternatives = NodeList.Copy(alternatives);

    /// <summary>Gets the operand tests, each a kind test or a name test; never another union.</summary>
    public IReadOnlyList<NodeTest> Alternatives { get; }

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
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitUnionNodeTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitUnionNodeTest(this);
}
