namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>The keyword argument <c>name := value</c> of a function call (production KeywordArgument, XPath 4.0).</summary>
internal sealed class KeywordArgument : Expression
{
    /// <summary>Initializes a new instance of the <see cref="KeywordArgument"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">The parameter name; its prefix is resolved at lowering.</param>
    /// <param name="value">The argument value.</param>
    public KeywordArgument(SourceSpan location, QualifiedName name, Expression value)
        : base(location)
    {
        Name = name;
        Value = value;
    }

    /// <summary>Gets the parameter name.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the argument value.</summary>
    public Expression Value { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [Name, Value];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitKeywordArgument(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitKeywordArgument(this);
}
