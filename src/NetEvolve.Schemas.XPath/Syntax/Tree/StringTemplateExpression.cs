namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>
/// A string template, <c>`fixed{ expr }fixed`</c> (production StringTemplate, XPath 4.0).
/// </summary>
/// <remarks>
/// A fixed part is a <see cref="StringLiteral"/> with its escapes already resolved (<c>{{</c>, <c>}}</c>, and two back-ticks); a variable part is
/// the tree of its expression. A variable part that is a string literal has the same expansion as a fixed part with that text, so the two forms
/// need no distinction. An empty variable part expands to the zero-length string and is omitted, as are empty fixed parts.
/// </remarks>
internal sealed class StringTemplateExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="StringTemplateExpression"/> class.</summary>
    /// <param name="location">The source location, from the opening to the closing back-tick.</param>
    /// <param name="parts">The fixed and variable parts in source order.</param>
    public StringTemplateExpression(SourceSpan location, IReadOnlyList<Expression> parts)
        : base(location) => Parts = NodeList.Copy(parts);

    /// <summary>Gets the fixed and variable parts in source order.</summary>
    public IReadOnlyList<Expression> Parts { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => Parts;

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitStringTemplateExpression(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitStringTemplateExpression(this);
}
