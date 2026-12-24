namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// A declaration that only sets one component of the static context: boundary-space, default collation, base URI, construction, ordering mode,
/// empty order, or copy-namespaces.
/// </summary>
internal sealed class SetterDeclaration : PrologDeclaration
{
    /// <summary>Initializes a new instance of the <see cref="SetterDeclaration"/> class.</summary>
    /// <param name="location">The offset and length of the declaration, with its separator.</param>
    /// <param name="kind">The kind of the setter.</param>
    /// <param name="value">
    /// The value: the keyword (<c>strip</c>, <c>preserve</c>, <c>ordered</c>, <c>unordered</c>, <c>least</c>, <c>greatest</c>), the two
    /// keywords of copy-namespaces joined by a comma (<c>no-preserve,inherit</c>), or the URI of the base URI and default collation.
    /// </param>
    /// <param name="valueSpan">The offset and length of the value in the query text.</param>
    public SetterDeclaration(SourceSpan location, SetterKind kind, string value, SourceSpan valueSpan)
        : base(location)
    {
        Kind = kind;
        Value = value;
        ValueSpan = valueSpan;
    }

    /// <summary>Gets the kind of the setter.</summary>
    public SetterKind Kind { get; }

    /// <summary>Gets the value.</summary>
    public string Value { get; }

    /// <summary>Gets the offset and length of the value in the query text.</summary>
    public SourceSpan ValueSpan { get; }

    /// <inheritdoc/>
    public override bool IsFirstPart => true;
}
