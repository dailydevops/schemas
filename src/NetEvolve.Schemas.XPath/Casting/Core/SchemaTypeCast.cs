namespace NetEvolve.Schemas.XPath.Casting.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The cast to a type that a schema provider defines, of any variety (Functions and Operators, 17.1): a built-in or user-defined atomic type,
/// a list type, or a union type (DEF-40, #52).
/// </summary>
/// <remarks>
/// <para>
/// A list type splits the lexical form at white space and casts every token to the item type; the whole list is then checked by the type, so a
/// facet on the list (length, pattern, enumeration) applies. A union type tries its member types in the order of the declaration, and the first
/// member that accepts the value wins; the type itself checks the lexical form of the result last. The source of a list cast is a string or an
/// untyped value, any other source is XPTY0004.
/// </para>
/// <para>
/// Limitations: the item type of a list is an atomic or a union type, never a list type; a union type whose members include a list type is
/// not in scope. Immutable and thread-safe when the type views are.
/// </para>
/// </remarks>
internal sealed class SchemaTypeCast
{
    private const int MaxDepth = 32;
    private static readonly char[] Whitespace = [' ', '\t', '\n', '\r'];

    private readonly Shape _shape;
    private readonly CastingTable _table;
    private readonly XdmTypeId _builtIn;
    private readonly UserAtomicCast? _atomic;
    private readonly IXPathSchemaType? _view;
    private readonly SchemaTypeCast? _item;
    private readonly SchemaTypeCast[] _members = [];

    private SchemaTypeCast(CastingTable table, XdmTypeId builtIn)
    {
        _shape = Shape.BuiltIn;
        _table = table;
        _builtIn = builtIn;
    }

    private SchemaTypeCast(CastingTable table, UserAtomicCast atomic)
    {
        _shape = Shape.UserAtomic;
        _table = table;
        _atomic = atomic;
        _builtIn = atomic.BuiltIn;
    }

    private SchemaTypeCast(CastingTable table, IXPathSchemaType? view, SchemaTypeCast item)
    {
        _shape = Shape.List;
        _table = table;
        _view = view;
        _item = item;
    }

    private SchemaTypeCast(CastingTable table, IXPathSchemaType view, SchemaTypeCast[] members)
    {
        _shape = Shape.Union;
        _table = table;
        _view = view;
        _members = members;
    }

    private enum Shape
    {
        BuiltIn,
        UserAtomic,
        List,
        Union,
    }

    /// <summary>Wraps the cast to a user-defined atomic type.</summary>
    /// <param name="atomic">The cast.</param>
    /// <param name="table">The casting table.</param>
    /// <returns>The cast.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static SchemaTypeCast FromAtomic(UserAtomicCast atomic, CastingTable table)
    {
        ArgumentNullException.ThrowIfNull(atomic);
        ArgumentNullException.ThrowIfNull(table);

        return new(table, atomic);
    }

    /// <summary>Creates the cast to a built-in list type, <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, or <c>xs:ENTITIES</c>.</summary>
    /// <param name="itemType">The item type of the list.</param>
    /// <param name="table">The casting table.</param>
    /// <returns>The cast; a string without a token is an invalid lexical form, as the list needs at least one item.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    public static SchemaTypeCast FromBuiltInList(XdmTypeId itemType, CastingTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        return new(table, null, new SchemaTypeCast(table, itemType));
    }

    /// <summary>Gets the types an item of the type can have: the built-in or user-defined atomic types at the leaves of the list item type and the union members.</summary>
    public IReadOnlyList<XdmTypeId> LeafTypes
    {
        get
        {
            var leaves = new List<XdmTypeId>();
            CollectLeaves(leaves);
            return leaves;
        }
    }

    /// <summary>Binds a type name against a provider.</summary>
    /// <param name="provider">The provider.</param>
    /// <param name="name">The expanded name of the type.</param>
    /// <param name="table">The casting table; every atomic leaf type must derive from one of its targets.</param>
    /// <param name="cast">The cast.</param>
    /// <returns><see langword="true"/> when the type and every type it names are in scope.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static bool TryBind(
        IXPathSchemaProvider provider,
        in XPathQName name,
        CastingTable table,
        out SchemaTypeCast? cast
    )
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(table);

        return TryBind(provider, name, table, 0, out cast);
    }

    /// <summary>Casts an atomic value.</summary>
    /// <param name="source">The value.</param>
    /// <param name="namespaces">The namespaces that resolve the prefix of a lexical form, <see langword="null"/> when the operand may not be cast from its lexical form.</param>
    /// <param name="result">The converted items, empty unless the status is <see cref="CastStatus.Ok"/>.</param>
    /// <returns>The status.</returns>
    public CastStatus TryCast(in XdmItem source, INamespaceContext? namespaces, out XdmSequence result)
    {
        var items = new List<XdmItem>(1);
        var status = TryCastCore(in source, namespaces, items);
        result = status == CastStatus.Ok ? XdmSequence.Create([.. items]) : XdmSequence.Empty;
        return status;
    }

    /// <summary>Tells whether a cast to one of the leaf types depends on the namespaces of the static context.</summary>
    /// <returns><see langword="true"/> when a leaf type is namespace-sensitive (<c>xs:QName</c>).</returns>
    public bool IsNamespaceSensitive()
    {
        foreach (var leaf in LeafBuiltIns())
        {
            if (_table.IsNamespaceSensitive(leaf))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryBind(
        IXPathSchemaProvider provider,
        in XPathQName name,
        CastingTable table,
        int depth,
        out SchemaTypeCast? cast
    )
    {
        cast = null;
        if (depth > MaxDepth)
        {
            return false;
        }

        if (XdmTypes.TryGet(name.NamespaceName, name.LocalName, out var builtIn))
        {
            if (!XdmTypes.IsAtomic(builtIn) || !table.IsTarget(builtIn))
            {
                return false;
            }

            cast = new SchemaTypeCast(table, builtIn);
            return true;
        }

        if (!provider.TryGetSimpleType(name, out var view) || view is null)
        {
            return false;
        }

        switch (view.Variety)
        {
            case XPathSchemaTypeVariety.Atomic:
                if (
                    !XdmUserTypes.TryResolve(provider, name, out var id, out _)
                    || !table.IsTarget(XdmUserTypes.BuiltInAncestor(id))
                )
                {
                    return false;
                }

                cast = new SchemaTypeCast(table, new UserAtomicCast(id, view, table));
                return true;
            case XPathSchemaTypeVariety.List:
                if (
                    view.ItemTypeName is not { } itemName
                    || !TryBind(provider, itemName, table, depth + 1, out var item)
                    || item!.IsList
                )
                {
                    return false;
                }

                cast = new SchemaTypeCast(table, view, item);
                return true;
            case XPathSchemaTypeVariety.Union:
                var names = view.MemberTypeNames;
                if (names is null || names.Count == 0)
                {
                    return false;
                }

                var members = new SchemaTypeCast[names.Count];
                for (var i = 0; i < members.Length; i++)
                {
                    if (!TryBind(provider, names[i], table, depth + 1, out var member) || member!.IsList)
                    {
                        return false;
                    }

                    members[i] = member;
                }

                cast = new SchemaTypeCast(table, view, members);
                return true;
            default:
                return false;
        }
    }

    private bool IsList => _shape == Shape.List || (_shape == Shape.Union && Array.Exists(_members, m => m.IsList));

    private void CollectLeaves(List<XdmTypeId> leaves)
    {
        switch (_shape)
        {
            case Shape.BuiltIn:
                leaves.Add(_builtIn);
                break;
            case Shape.UserAtomic:
                leaves.Add(_atomic!.Handle);
                break;
            case Shape.List:
                _item!.CollectLeaves(leaves);
                break;
            default:
                foreach (var member in _members)
                {
                    member.CollectLeaves(leaves);
                }

                break;
        }
    }

    private IEnumerable<XdmTypeId> LeafBuiltIns()
    {
        switch (_shape)
        {
            case Shape.BuiltIn or Shape.UserAtomic:
                yield return _builtIn;
                break;
            case Shape.List:
                foreach (var leaf in _item!.LeafBuiltIns())
                {
                    yield return leaf;
                }

                break;
            default:
                foreach (var member in _members)
                {
                    foreach (var leaf in member.LeafBuiltIns())
                    {
                        yield return leaf;
                    }
                }

                break;
        }
    }

    private CastStatus TryCastCore(in XdmItem source, INamespaceContext? namespaces, List<XdmItem> items)
    {
        switch (_shape)
        {
            case Shape.BuiltIn:
                var builtIn = _table.TryCast(in source, _builtIn, namespaces, out var value);
                if (builtIn == CastStatus.Ok)
                {
                    items.Add(value);
                }

                return builtIn;
            case Shape.UserAtomic:
                var user = _atomic!.TryCast(in source, namespaces, out var typed);
                if (user == CastStatus.Ok)
                {
                    items.Add(typed);
                }

                return user;
            case Shape.List:
                return CastList(in source, namespaces, items);
            default:
                return CastUnion(in source, namespaces, items);
        }
    }

    private CastStatus CastList(in XdmItem source, INamespaceContext? namespaces, List<XdmItem> items)
    {
        if (!TryReadText(in source, out var text))
        {
            return CastStatus.NotAllowed;
        }

        var normalized = text;
        if (_view is not null && !_view.TryValidate(text, out normalized))
        {
            return CastStatus.InvalidLexical;
        }

        var tokens = normalized.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries);
        if (_view is null && tokens.Length == 0)
        {
            return CastStatus.InvalidLexical;
        }

        var start = items.Count;
        foreach (var token in tokens)
        {
            var status = _item!.TryCastCore(XdmItem.FromString(token), namespaces, items);
            if (status != CastStatus.Ok)
            {
                items.RemoveRange(start, items.Count - start);
                return status;
            }
        }

        return CastStatus.Ok;
    }

    private CastStatus CastUnion(in XdmItem source, INamespaceContext? namespaces, List<XdmItem> items)
    {
        var failure = CastStatus.NotAllowed;
        foreach (var member in _members)
        {
            var attempt = new List<XdmItem>(1);
            var status = member.TryCastCore(in source, namespaces, attempt);
            if (status != CastStatus.Ok)
            {
                // A member that cannot take the source type at all does not hide the error of a later one.
                if (failure == CastStatus.NotAllowed)
                {
                    failure = status;
                }

                continue;
            }

            // The union type has the last word on the lexical form of the value.
            if (!UnionAccepts(in source, attempt))
            {
                return CastStatus.InvalidLexical;
            }

            items.AddRange(attempt);
            return CastStatus.Ok;
        }

        return failure;
    }

    private bool UnionAccepts(in XdmItem source, List<XdmItem> attempt)
    {
        if (TryReadText(in source, out var text))
        {
            return _view!.TryValidate(text, out _);
        }

        return attempt.Count == 1
            && _table.TryCast(attempt[0], XdmTypeId.XsString, out var canonical) == CastStatus.Ok
            && canonical.TryGetString(out var form)
            && _view!.TryValidate(form!, out _);
    }

    private static bool TryReadText(in XdmItem source, out string text)
    {
        var effective = XdmUserTypes.BuiltInAncestor(source.TypeId);
        if (effective == XdmTypeId.UntypedAtomic && source.TryGetUntypedAtomic(out var untyped))
        {
            text = untyped!;
            return true;
        }

        if (XdmTypes.IsDerivedFrom(effective, XdmTypeId.XsString) && source.TryGetString(out var written))
        {
            text = written!;
            return true;
        }

        text = string.Empty;
        return false;
    }
}
