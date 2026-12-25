namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>xnode()</c> (production AnyXNodeType, XPath 4.0): matches every XNode and no JNode.</summary>
internal sealed class AnyXNodeTest : KindTest
{
    /// <summary>Initializes a new instance of the <see cref="AnyXNodeTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    public AnyXNodeTest(SourceSpan location)
        : base(location) { }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitAnyXNodeTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitAnyXNodeTest(this);
}
