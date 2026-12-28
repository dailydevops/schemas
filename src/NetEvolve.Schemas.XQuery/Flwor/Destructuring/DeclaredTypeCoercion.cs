namespace NetEvolve.Schemas.XQuery.Flwor.Destructuring;

using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// Under XQuery 4.0 the declared type of a <see langword="for"/> or <see langword="let"/> variable coerces the bound value (the coercion rules) instead
/// of only checking it. The clause parsers apply the rule by wrapping the source of the binding in a <see cref="BoundedCoercionExpression"/>, which runs the coercion plan of the XPath <c>coerce as</c>
/// expression, and dropping the declaration, so the conversion and its errors are those of the XPath package and no stage of the core is copied.
/// </summary>
internal static class DeclaredTypeCoercion
{
    /// <summary>Wraps the source of a <see langword="let"/> binding: the whole value is coerced to the declared type.</summary>
    /// <param name="source">The source of the binding.</param>
    /// <param name="type">The declared type, or <see langword="null"/>.</param>
    /// <returns>The source, coerced when a type is declared.</returns>
    public static Expression ForValue(Expression source, SequenceType? type) =>
        type is null ? source : new BoundedCoercionExpression(source.Location, source, type);

    /// <summary>Wraps the source of an item <see langword="for"/> binding: each item is coerced to the item type of the declaration.</summary>
    /// <param name="source">The source of the binding.</param>
    /// <param name="type">The declared type, or <see langword="null"/>.</param>
    /// <returns>The source, coerced when a type is declared.</returns>
    /// <remarks>The declared occurrence is of no use for an item: an item matches <c>T?</c> as it matches <c>T</c>. The declaration <c>empty-sequence()</c> has no item type and is checked, not coerced.</remarks>
    public static Expression ForItems(Expression source, SequenceType? type) =>
        type?.ItemType is null
            ? source
            : new BoundedCoercionExpression(
                source.Location,
                source,
                new SequenceType(type.Location, type.ItemType, Occurrence.ZeroOrMore)
            );

    /// <summary>Tells whether <see cref="ForItems"/> takes over the declaration, so that the binding no longer carries the type.</summary>
    /// <param name="type">The declared type, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the type has an item type.</returns>
    public static bool Takes(SequenceType? type) => type?.ItemType is not null;
}
