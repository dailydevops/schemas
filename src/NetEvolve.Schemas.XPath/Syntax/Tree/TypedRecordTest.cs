namespace NetEvolve.Schemas.XPath.Syntax.Tree;

using System.Collections.Generic;

/// <summary><c>record(a as T, b)</c> (production TypedRecordType, XPath 4.0): a simple record type.</summary>
internal sealed class TypedRecordTest : ItemType
{
    /// <summary>Initializes a new instance of the <see cref="TypedRecordTest"/> class.</summary>
    /// <param name="location">The source location.</param>
    /// <param name="fields">The field declarations, in the order written.</param>
    public TypedRecordTest(SourceSpan location, IReadOnlyList<RecordFieldDeclaration> fields)
        : base(location) => Fields = NodeList.Copy(fields);

    /// <summary>Gets the field declarations.</summary>
    public IReadOnlyList<RecordFieldDeclaration> Fields { get; }

    /// <inheritdoc />
    public override IReadOnlyList<SyntaxNode> Children
    {
        get
        {
            List<SyntaxNode> children = [];
            children.AddRange(Fields);
            return children.AsReadOnly();
        }
    }

    /// <inheritdoc />
    public override void Accept(SyntaxVisitor visitor) => visitor.VisitTypedRecordTest(this);

    /// <inheritdoc />
    public override TResult? Accept<TResult>(SyntaxVisitor<TResult> visitor)
        where TResult : default => visitor.VisitTypedRecordTest(this);
}
