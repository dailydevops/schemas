namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>One field of a <c>declare record</c> declaration: <c>%fixed? name (as SequenceType)? (:= ExprSingle)?</c>.</summary>
internal sealed class RecordFieldDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="RecordFieldDeclaration"/> class.</summary>
    /// <param name="name">The field name, an NCName.</param>
    /// <param name="location">The offset and length of the field name.</param>
    /// <param name="type">The declared type, <see langword="null"/> for <c>item()*</c>.</param>
    /// <param name="initializer">The initializing expression, <see langword="null"/> for none.</param>
    /// <param name="isFixed">Whether the field is <c>%fixed</c>.</param>
    public RecordFieldDeclaration(
        string name,
        SourceSpan location,
        SequenceType? type,
        Expression? initializer,
        bool isFixed
    )
    {
        Name = name;
        Location = location;
        Type = type;
        Initializer = initializer;
        IsFixed = isFixed;
    }

    /// <summary>Gets the field name.</summary>
    public string Name { get; }

    /// <summary>Gets the offset and length of the field name.</summary>
    public SourceSpan Location { get; }

    /// <summary>Gets the declared type, <see langword="null"/> for <c>item()*</c>.</summary>
    public SequenceType? Type { get; }

    /// <summary>Gets the initializing expression, <see langword="null"/> for none.</summary>
    public Expression? Initializer { get; }

    /// <summary>Gets a value indicating whether the field is <c>%fixed</c>.</summary>
    public bool IsFixed { get; }
}
