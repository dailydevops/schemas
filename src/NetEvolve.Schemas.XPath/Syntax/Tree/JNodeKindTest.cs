namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>jnode(...)</c> as the node test of an axis step (XPath 4.0, "Type Tests"): it selects the JNodes that match the JNode type.</summary>
internal sealed class JNodeKindTest : KindTest
{
    /// <summary>Initializes a new instance of the <see cref="JNodeKindTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="type">The JNode type.</param>
    public JNodeKindTest(SourceSpan location, JNodeType type)
        : base(location) => Type = type;

    /// <summary>Gets the JNode type that a node has to match.</summary>
    public JNodeType Type { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Type];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitJNodeKindTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitJNodeKindTest(this);
}
