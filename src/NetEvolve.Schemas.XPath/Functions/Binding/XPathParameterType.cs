namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The expected type of one function parameter: an item type and an occurrence indicator, or a bound sequence type.</summary>
/// <remarks>
/// <para><see langword="default"/> is <c>item()</c> exactly once.</para>
/// <para>
/// A signature of the library names the item types of <see cref="XPathItemType"/>. <see cref="FromSequenceType"/> gives any sequence type
/// that the shared matcher binds: the item types of the enumeration keep their conversion rules, a further atomic type is matched by
/// derivation after the atomization and the cast of <c>xs:untypedAtomic</c>, and a kind test or <c>empty-sequence()</c> is matched by
/// the matcher without atomization.
/// </para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XPathParameterType
{
    private static readonly Dictionary<XdmTypeId, XPathItemType> Named = NamedItemTypes();

    /// <summary>Initializes a new instance of the <see cref="XPathParameterType"/> struct.</summary>
    /// <param name="itemType">The item type.</param>
    /// <param name="occurrence">The occurrence indicator.</param>
    /// <exception cref="System.ArgumentOutOfRangeException">An argument is not a defined value, or the item type is <see cref="XPathItemType.Other"/>.</exception>
    public XPathParameterType(XPathItemType itemType, Occurrence occurrence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)itemType, (int)XPathItemType.Item);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)itemType, (int)XPathItemType.DayTimeDuration);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)occurrence, (int)Occurrence.ExactlyOne);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)occurrence, (int)Occurrence.OneOrMore);

        ItemType = itemType;
        Occurrence = occurrence;
        AtomicTypeId = AtomicTypeOf(itemType);
        Matcher = null;
        UserCast = null;
        UntypedError = null;
    }

    private XPathParameterType(
        XPathItemType itemType,
        Occurrence occurrence,
        XdmTypeId atomicType,
        SequenceTypeMatcher? matcher,
        UserAtomicCast? userCast = null,
        bool rejectsJNode = false,
        XPathErrorCode? untypedError = null
    )
    {
        UntypedError = untypedError;
        RejectsJNode = rejectsJNode;
        ItemType = itemType;
        Occurrence = occurrence;
        AtomicTypeId = atomicType;
        Matcher = matcher;
        UserCast = userCast;
    }

    /// <summary>Gets the item type; <see cref="XPathItemType.Other"/> for a type that the enumeration does not name.</summary>
    public XPathItemType ItemType { get; }

    /// <summary>Gets the occurrence indicator; <see cref="Syntax.Tree.Occurrence.ZeroOrOne"/> stands for <c>empty-sequence()</c>, which <see cref="Matcher"/> decides.</summary>
    public Occurrence Occurrence { get; }

    /// <summary>Gets the handle of the atomic type that the item type names; <see langword="default"/> for <c>item()</c>, <c>node()</c>, <c>numeric</c>, a kind test, and <c>empty-sequence()</c>.</summary>
    public XdmTypeId AtomicTypeId { get; }

    /// <summary>Gets the matcher that decides a kind test or <c>empty-sequence()</c>; <see langword="null"/> for every other type.</summary>
    public SequenceTypeMatcher? Matcher { get; }

    /// <summary>Gets the cast to the user-defined atomic type of a schema provider that the parameter names; <see langword="null"/> for every other type.</summary>
    internal UserAtomicCast? UserCast { get; }

    /// <summary>
    /// Gets the type error of an <c>xs:untypedAtomic</c> argument when the expected type is namespace-sensitive (<c>xs:QName</c>,
    /// <c>xs:NOTATION</c>, or derived from one), which the function conversion rules never cast to: XPTY0004 up to XPath 2.0 and XQuery
    /// 1.0, XPTY0117 later; <see langword="null"/> for every other type.
    /// </summary>
    internal XPathErrorCode? UntypedError { get; }

    /// <summary>Gets a value indicating whether an argument that is a JNode is an error instead of being atomized: the key of a map (decision 4 of #3011).</summary>
    internal bool RejectsJNode { get; }

    /// <summary>Creates the type of a map key: <c>xs:anyAtomicType</c> with the given occurrence, for which a JNode is not atomized.</summary>
    /// <param name="occurrence">The occurrence indicator.</param>
    /// <returns>The parameter type.</returns>
    internal static XPathParameterType MapKey(Occurrence occurrence) =>
        new(XPathItemType.AnyAtomic, occurrence, AtomicTypeOf(XPathItemType.AnyAtomic), null, null, rejectsJNode: true);

    /// <summary>Binds a sequence type as the type of a parameter.</summary>
    /// <param name="syntax">The syntax of the sequence type; no item type stands for <c>empty-sequence()</c>.</param>
    /// <param name="context">The static context that resolves prefixes and the default namespace.</param>
    /// <returns>The parameter type.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">A prefix is not bound (XPST0081), a type name is not a built-in type (XPST0051), or a schema declaration is named (XPST0008).</exception>
    public static XPathParameterType FromSequenceType(SequenceType syntax, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(syntax);
        ArgumentNullException.ThrowIfNull(context);

        var occurrence = syntax.Occurrence;
        // A parenthesized item type is the item type inside (XPath 3.1, 2.5.5), so the conversion rules apply to it as they do without parentheses.
        var item = syntax.ItemType;
        while (item is ParenthesizedItemType parenthesized)
        {
            item = parenthesized.Inner;
        }

        // A named item type is its definition; the original syntax still binds through the matcher, which expands the name itself.
        var original = context;
        var expanded = Types.NamedItemTypes.Expand(item, context, out var declared);
        if (Types.LabeledRecordTypes.TryResolve(expanded, declared, out _))
        {
            // The nominal match decides; the conversion rules of a labeled record type are those of the coercion plan.
            return new(XPathItemType.Other, occurrence, default, SequenceTypeMatcher.Create(syntax, original));
        }

        if (!ReferenceEquals(expanded, item) && expanded is not AtomicType)
        {
            var named = SequenceTypeMatcher.Create(syntax, context);
            return new(XPathItemType.Other, occurrence, default, named);
        }

        item = expanded;
        context = declared;
        switch (item)
        {
            case AnyItemType:
                return new(XPathItemType.Item, occurrence, default, null);
            // Under V40 node() also matches a JNode, which the item type Node (an XNode) does not cover.
            case KindItemType { Test: AnyKindTest } when context.Version < XPathVersion.V40:
                return new(XPathItemType.Node, occurrence, default, null);
            case AtomicType when ItemTypeMatcher.IsErrorType(item, context):
                // XPath 4.0, xs:error: the matcher decides, because no value has the type.
                return new(XPathItemType.Other, occurrence, default, SequenceTypeMatcher.Create(syntax, original));
            case AtomicType:
                var bound = ItemTypeMatcher.Bind(item, context);
                if (bound.IsNumeric)
                {
                    return new(XPathItemType.Numeric, occurrence, default, null);
                }

                var atomic = bound.Type;
                // An untyped argument is cast to a user-defined type with the validation of the provider (XPath 2.0, 3.1.5.1).
                UserAtomicCast? userCast = null;
                if (
                    atomic.Value >= XdmUserTypes.FirstHandle
                    && CastingCatalog.Default.Table is { } table
                    && table.IsTarget(XdmUserTypes.BuiltInAncestor(atomic))
                    && ItemTypeMatcher.TryResolveUser(((AtomicType)item).Name, context, out _, out var view)
                    && view is not null
                )
                {
                    userCast = new UserAtomicCast(atomic, view, table);
                }

                return new(
                    Named.TryGetValue(atomic, out var named) ? named : XPathItemType.Other,
                    occurrence,
                    atomic,
                    null,
                    userCast,
                    untypedError: !IsNamespaceSensitive(atomic) ? null
                        : original.Version < XPathVersion.V30 ? XPathErrorCodes.XPTY0004
                        : XPathErrorCodes.XPTY0117
                );
            default:
                // A kind test, or empty-sequence() with no item type: the matcher binds both and checks the occurrence itself.
                var matcher = SequenceTypeMatcher.Create(syntax, context);
                var indicator = syntax.ItemType is null ? Occurrence.ZeroOrOne : occurrence;
                return new(XPathItemType.Other, indicator, default, matcher);
        }
    }

    private static bool IsNamespaceSensitive(XdmTypeId type)
    {
        var builtIn = type.Value >= XdmUserTypes.FirstHandle ? XdmUserTypes.BuiltInAncestor(type) : type;
        return builtIn == XdmTypes.Get("QName") || builtIn == XdmTypes.Get("NOTATION");
    }

    private static XdmTypeId AtomicTypeOf(XPathItemType itemType) =>
        itemType switch
        {
            XPathItemType.AnyAtomic => XdmTypes.Get("anyAtomicType"),
            XPathItemType.UntypedAtomic => XdmTypeId.UntypedAtomic,
            _ => UntypedAtomicCast.TypeOf(itemType) ?? default,
        };

    // The enumeration members that name an atomic type, by handle, so that a sequence type of such a type converts as a signature does.
    private static Dictionary<XdmTypeId, XPathItemType> NamedItemTypes()
    {
        var named = new Dictionary<XdmTypeId, XPathItemType>();
        for (var type = XPathItemType.AnyAtomic; type <= XPathItemType.DayTimeDuration; type++)
        {
            if (type != XPathItemType.Numeric)
            {
                named.Add(AtomicTypeOf(type), type);
            }
        }

        return named;
    }
}
