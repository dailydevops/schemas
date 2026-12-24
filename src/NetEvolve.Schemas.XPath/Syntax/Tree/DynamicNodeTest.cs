namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>XPath 4.0 dynamic node test, an enclosed expression after an axis (production DynamicNodeTest); the content is <see langword="null"/> for <c>{}</c>.</summary>
internal sealed class DynamicNodeTest : NodeTest
{
    /// <summary>Initializes a new instance of the <see cref="DynamicNodeTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="content">Gets the expression that computes the names, or <see langword="null"/> for <c>{}</c>, which selects nothing.</param>
    public DynamicNodeTest(SourceSpan location, Expression? content)
        : base(location) => Content = content;

    /// <summary>Gets the expression that computes the names, or <see langword="null"/> for <c>{}</c>, which selects nothing.</summary>
    public Expression? Content { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (Content is not null)
            {
                children.Add(Content);
            }

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitDynamicNodeTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitDynamicNodeTest(this);
}
