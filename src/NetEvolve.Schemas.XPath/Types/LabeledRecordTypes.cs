namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>Resolves the name of a labeled record type in an item type.</summary>
internal static class LabeledRecordTypes
{
    /// <summary>Tells whether an item type is the name of a labeled record type of the static context, or under XPath 4.0 of a built-in one.</summary>
    /// <param name="item">The item type, after the expansion of the named item types.</param>
    /// <param name="context">The static context of the use.</param>
    /// <param name="type">The type when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the item type names a labeled record type.</returns>
    public static bool TryResolve(ItemType? item, XPathStaticContext context, out LabeledRecordType type)
    {
        type = null!;
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        return item is AtomicType atomic
            && NamedItemTypes.TryExpandName(atomic.Name, context, out var name)
            && (
                context.LabeledRecordTypes?.TryGet(name, out type) == true
                || (context.Version == XPathVersion.V40 && BuiltInRecordTypes.TryGet(name, out type))
            );
    }

    /// <summary>Tells whether the name of a single type (the target of a cast) is a labeled record type of the static context, or a named item type that stands for one.</summary>
    /// <param name="name">The name.</param>
    /// <param name="context">The static context of the use.</param>
    /// <param name="type">The type when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the name is a labeled record type.</returns>
    public static bool TryResolve(QualifiedName name, XPathStaticContext context, out LabeledRecordType type)
    {
        type = null!;
        if (context.LabeledRecordTypes is null && context.Version != XPathVersion.V40)
        {
            return false;
        }

        // The name may be a named item type that stands for a labeled record type.
        var item = NamedItemTypes.Expand(new AtomicType(name.Location, name), context, out var declared);
        return TryResolve(item, declared, out type);
    }
}
