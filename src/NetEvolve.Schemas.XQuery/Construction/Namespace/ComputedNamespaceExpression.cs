#pragma warning disable CA1716 // Folder-mandated namespace (NE0002) collides with the VB keyword
namespace NetEvolve.Schemas.XQuery.Construction.Namespace;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A computed namespace constructor (XQuery 3.0, section 3.9.3.7): the prefix, as an NCName or an expression, and the URI expression.</summary>
internal sealed class ComputedNamespaceExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="ComputedNamespaceExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="literalPrefix">The prefix written as an NCName, or <see langword="null"/> when the constructor has a prefix expression.</param>
    /// <param name="prefixExpression">The prefix expression, or <see langword="null"/> when the constructor has a literal prefix.</param>
    /// <param name="uri">The URI expression.</param>
    public ComputedNamespaceExpression(
        SourceSpan location,
        string? literalPrefix,
        Expression? prefixExpression,
        Expression uri
    )
        : base(location)
    {
        LiteralPrefix = literalPrefix;
        PrefixExpression = prefixExpression;
        Uri = uri;
    }

    /// <summary>Gets the prefix written as an NCName, or <see langword="null"/>.</summary>
    public string? LiteralPrefix { get; }

    /// <summary>Gets the prefix expression, or <see langword="null"/>.</summary>
    public Expression? PrefixExpression { get; }

    /// <summary>Gets the URI expression.</summary>
    public Expression Uri { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (PrefixExpression is not null)
            {
                children.Add(PrefixExpression);
            }

            children.Add(Uri);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);
}
