namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>record(*)</c> (production AnyRecordType, XPath 4.0).</summary>
internal sealed class AnyRecordTest : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="AnyRecordTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    public AnyRecordTest(SourceSpan location)
        : base(location) { }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitAnyRecordTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitAnyRecordTest(this);
}
