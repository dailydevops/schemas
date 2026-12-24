namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;

/// <summary>
/// The in-scope named item types of a static context (XPath 4.0, <c>in-scope named item types</c>): a host language declares a name for an
/// item type, and the name is then usable wherever an item type may appear. The item type is kept with the static context of its
/// declaration, because its prefixes bind there and not at the place of use.
/// </summary>
internal interface IXPathNamedItemTypes
{
    /// <summary>Looks a named item type up.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="itemType">The item type when the result is <see langword="true"/>.</param>
    /// <param name="declaration">The static context of the declaration, which resolves the names inside <paramref name="itemType"/>.</param>
    /// <returns><see langword="true"/> when the name is a named item type.</returns>
    bool TryGet(XPathQName name, out ItemType itemType, out XPathStaticContext declaration);
}

/// <summary>Replaces the name of a named item type by its definition (XPath 4.0, named item types are abbreviations).</summary>
internal static class NamedItemTypes
{
    // The host rejects a cycle when it builds the table; the bound only keeps a malformed table from looping.
    private const int MaxExpansions = 64;

    /// <summary>Expands an item type while it is the name of a named item type; every other item type is returned as it is.</summary>
    /// <param name="item">The item type.</param>
    /// <param name="context">The static context of the use.</param>
    /// <param name="resolved">The static context that resolves the names inside the result: the declaration of the last expanded name, or <paramref name="context"/>.</param>
    /// <returns>The item type that the name stands for, or <paramref name="item"/>.</returns>
    internal static ItemType Expand(ItemType item, XPathStaticContext context, out XPathStaticContext resolved)
    {
        resolved = context;
        for (var i = 0; i < MaxExpansions; i++)
        {
            while (item is ParenthesizedItemType parenthesized)
            {
                item = parenthesized.Inner;
            }

            if (
                resolved.NamedItemTypes is not { } table
                || item is not AtomicType atomic
                || !TryExpandName(atomic.Name, resolved, out var name)
                || !table.TryGet(name, out var inner, out var declaration)
            )
            {
                return item;
            }

            item = inner;
            resolved = declaration;
        }

        return item;
    }

    private static bool TryExpandName(QualifiedName name, XPathStaticContext context, out XPathQName expanded)
    {
        expanded = default;
        if (name.NamespaceUri is { } uri)
        {
            expanded = new XPathQName(uri, name.LocalName);
            return true;
        }

        if (name.Prefix is null)
        {
            expanded = new XPathQName(context.DefaultElementNamespace ?? string.Empty, name.LocalName);
            return true;
        }

        if (!context.TryResolveNamespace(name.Prefix, out var resolved))
        {
            return false;
        }

        expanded = new XPathQName(resolved!, name.LocalName);
        return true;
    }
}
