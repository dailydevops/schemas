namespace NetEvolve.Schemas.XQuery.Construction.Direct;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>A direct element constructor (XQuery 1.0, section 3.7.1): the name, the attributes, and the content with its enclosed expressions.</summary>
internal sealed class DirectElementExpression : Expression
{
    /// <summary>Initializes a new instance of the <see cref="DirectElementExpression"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">The name as written.</param>
    /// <param name="attributes">The attributes, namespace declaration attributes included, in source order.</param>
    /// <param name="content">The content.</param>
    public DirectElementExpression(
        SourceSpan location,
        QualifiedName name,
        IReadOnlyList<DirectAttribute> attributes,
        IReadOnlyList<DirectPart> content
    )
        : base(location)
    {
        Name = name;
        Attributes = attributes;
        Content = content;
    }

    /// <summary>Gets the name as written.</summary>
    public QualifiedName Name { get; }

    /// <summary>Gets the attributes in source order.</summary>
    public IReadOnlyList<DirectAttribute> Attributes { get; }

    /// <summary>Gets the content.</summary>
    public IReadOnlyList<DirectPart> Content { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [Name];
            foreach (var attribute in Attributes)
            {
                children.Add(attribute.Name);
                AddExpressions(children, attribute.Parts);
            }

            AddExpressions(children, Content);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitExtension(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitExtension(this);

    private static void AddExpressions(List<SyntaxNode> children, IReadOnlyList<DirectPart> parts)
    {
        foreach (var part in parts)
        {
            if (part.Expression is not null)
            {
                children.Add(part.Expression);
            }
        }
    }
}
