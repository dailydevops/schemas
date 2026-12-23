namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A test-only expression a host language would add to the tree: it derives from the XPath base classes.</summary>
internal sealed class HostNode : Expression
{
    private readonly SyntaxNode[] _children;

    public HostNode(SourceSpan location, params SyntaxNode[] children)
        : base(location) => _children = children;

    public override IReadOnlyList<SyntaxNode> Children => _children;

    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
