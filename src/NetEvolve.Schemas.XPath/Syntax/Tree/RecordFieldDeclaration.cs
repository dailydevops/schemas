namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary>One field of a record type: a name and an optional type (production FieldDecl, XPath 4.0).</summary>
internal sealed class RecordFieldDeclaration : SyntaxNode
{
    /// <summary>Initializes a new instance of the <see cref="RecordFieldDeclaration"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">The field name.</param>
    /// <param name="type">The declared type; <see langword="null"/> when none is written, which means <c>item()*</c>.</param>
    public RecordFieldDeclaration(SourceSpan location, string name, SequenceType? type)
        : base(location)
    {
        Name = name;
        Type = type;
    }

    /// <summary>Gets the field name.</summary>
    public string Name { get; }

    /// <summary>Gets the declared type; <see langword="null"/> when none is written, which means <c>item()*</c>.</summary>
    public SequenceType? Type { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (Type is not null)
            {
                children.Add(Type);
            }

            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitRecordFieldDeclaration(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitRecordFieldDeclaration(this);
}
