namespace NetEvolve.Schemas.XQuery.Construction.DirectOther;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A direct comment or processing instruction constructor (XQuery 1.0, sections 3.7.1.4 and 3.7.1.5). Its content is literal text.</summary>
internal sealed class DirectOtherExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="DirectOtherExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="kind">The kind of the constructor.</param>
    /// <param name="target">The target of a processing instruction, <see langword="null"/> for a comment.</param>
    /// <param name="content">The literal content, line ends normalized.</param>
    public DirectOtherExpression(SourceSpan location, DirectOtherKind kind, string? target, string content)
        : base(location)
    {
        Kind = kind;
        Target = target;
        Content = content;
    }

    /// <summary>Gets the kind of the constructor.</summary>
    public DirectOtherKind Kind { get; }

    /// <summary>Gets the target of a processing instruction, or <see langword="null"/>.</summary>
    public string? Target { get; }

    /// <summary>Gets the literal content.</summary>
    public string Content { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children => [];

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
