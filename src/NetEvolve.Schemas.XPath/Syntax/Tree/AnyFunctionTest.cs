namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>function(*)</c> (production AnyFunctionTest, XPath 3.0).</summary>
internal sealed class AnyFunctionTest : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="AnyFunctionTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="annotations">The annotation assertions in front of the test (XQuery 3.0), none when it has none.</param>
    public AnyFunctionTest(SourceSpan location, IReadOnlyList<Annotation>? annotations = null)
        : base(location) => Annotations = annotations ?? [];

    /// <summary>Gets the annotation assertions in front of the test (XQuery 3.0), empty when it has none.</summary>
    public IReadOnlyList<Annotation> Annotations { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitAnyFunctionTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitAnyFunctionTest(this);
}
