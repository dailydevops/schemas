namespace NetEvolve.Schemas.XPath.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;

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
    internal static ItemType? Expand(ItemType? item, XPathStaticContext context, out XPathStaticContext resolved)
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

    /// <summary>Checks the key type of a map type (XPath 4.0): it is a generalized atomic type, with the named item types it uses expanded.</summary>
    /// <param name="map">The map type.</param>
    /// <param name="context">The static context of the use.</param>
    /// <exception cref="XPathException">The key type is a kind test, a function test, or another type that is no atomic type (XPST0152).</exception>
    internal static void CheckMapKey(TypedMapTest map, XPathStaticContext context)
    {
        if (context.Version >= XPathVersion.V40 && !IsGeneralizedAtomic(map.KeyType, context, 0))
        {
            throw XPathErrors.Exception(
                XPathErrorCodes.XPST0152,
                map.KeyType.Location.Offset,
                map.KeyType.Location.Length
            );
        }
    }

    // An atomic type, an enumeration, or a choice of those; a name that no table defines is an atomic type name, and the binder reports it when it is not.
    private static bool IsGeneralizedAtomic(ItemType type, XPathStaticContext context, int depth)
    {
        if (depth > MaxExpansions)
        {
            return false;
        }

        var item = Expand(type, context, out var declared);
        return item switch
        {
            EnumerationType => true,
            AtomicType atomic => !LabeledRecordTypes.TryResolve(atomic.Name, declared, out _),
            ChoiceItemType choice => AllAtomic(choice, declared, depth + 1),
            _ => false,
        };
    }

    private static bool AllAtomic(ChoiceItemType choice, XPathStaticContext context, int depth)
    {
        foreach (var alternative in choice.Alternatives)
        {
            if (!IsGeneralizedAtomic(alternative, context, depth))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool TryExpandName(QualifiedName name, XPathStaticContext context, out XPathQName expanded)
    {
        expanded = default;
        if (name.NamespaceUri is { } uri)
        {
            expanded = new XPathQName(uri, name.LocalName);
            return true;
        }

        if (name.Prefix is null)
        {
            expanded = new XPathQName(
                context.AnyElementNamespace
                    ? "http://www.w3.org/2001/XMLSchema"
                    : context.DefaultElementNamespace ?? string.Empty,
                name.LocalName
            );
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
