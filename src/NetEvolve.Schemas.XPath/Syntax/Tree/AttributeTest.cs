namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>attribute()</c> (productions AttributeTest, AttribNameOrWildcard, AttributeName).</summary>
internal sealed class AttributeTest : KindTest
{
    /// <summary>Initializes a new instance of the <see cref="AttributeTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="name">Gets the attribute name, or <see langword="null"/> for <c>*</c> or none.</param>
    /// <param name="typeName">Gets the type name (production TypeName), or <see langword="null"/>.</param>
    /// <param name="nameUnion">Gets the name tests of an XPath 4.0 name test union, <see langword="null"/> for a single name or <c>*</c>; then <paramref name="name"/> is <see langword="null"/>.</param>
    public AttributeTest(
        SourceSpan location,
        QualifiedName? name,
        QualifiedName? typeName,
        IReadOnlyList<NameTest>? nameUnion = null
    )
        : base(location)
    {
        NameUnion = nameUnion is null ? null : NodeList.Copy(nameUnion);
        Name = name;
        TypeName = typeName;
    }

    /// <summary>Gets the attribute name, or <see langword="null"/> for <c>*</c> or none.</summary>
    public QualifiedName? Name { get; }

    /// <summary>Gets the name tests of an XPath 4.0 name test union (production NameTestUnion), <see langword="null"/> for a single name or <c>*</c>; a node matches when any of them matches.</summary>
    public IReadOnlyList<NameTest>? NameUnion { get; }

    /// <summary>Gets the type name (production TypeName), or <see langword="null"/>.</summary>
    public QualifiedName? TypeName { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            if (Name is not null)
            {
                children.Add(Name);
            }
            if (NameUnion is not null)
            {
                children.AddRange(NameUnion);
            }
            if (TypeName is not null)
            {
                children.Add(TypeName);
            }
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitAttributeTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitAttributeTest(this);
}
