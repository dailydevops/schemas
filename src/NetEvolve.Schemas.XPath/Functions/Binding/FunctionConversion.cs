namespace NetEvolve.Schemas.XPath.Functions.Binding;

using System;
using System.Buffers;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The function conversion rules (XPath 2.0, 3.1.5, with the type promotion of B.1): the argument is atomized, each
/// <c>xs:untypedAtomic</c> item is cast to the expected atomic type through the casting table (<see cref="UntypedAtomicCast"/>), each numeric item is promoted, each <c>xs:anyURI</c> item is
/// promoted to <c>xs:string</c>, and the result must match the expected type, or XPTY0004 is raised. A kind test or <c>empty-sequence()</c>
/// is matched by the shared sequence type matcher (<see cref="SequenceTypeMatcher"/>) without atomization.
/// </summary>
/// <remarks>
/// Limitations: nodes atomize with the untyped default, so annotated nodes await schema-aware processing (DEF-40, #52); the
/// derivation check is the one of the built-in type table (<see cref="XdmTypes.IsDerivedFrom"/>), so an item of a derived type keeps its
/// type for every base type, and an atomic type outside the item types of <see cref="XPathItemType"/> is not promoted to; XPath 1.0
/// compatibility mode is not
/// applied here: <see cref="Compatibility.CompatibilityFunctionConversion"/> runs in front of these rules. A singleton argument allocates nothing in the binding layer unless an <c>xs:untypedAtomic</c> value is cast to a decimal, date and time, or
/// duration value, which is boxed (#661).
/// </remarks>
internal static class FunctionConversion
{
    /// <summary>Converts one argument to the expected type, atomizing nodes with an annotation source.</summary>
    /// <param name="argument">The argument as evaluated.</param>
    /// <param name="type">The expected type.</param>
    /// <param name="source">The annotation source that supplies typed values.</param>
    /// <param name="limits">The limits that bound the nesting of arrays to atomize; the defaults when <see langword="null"/>.</param>
    /// <param name="context">The evaluation context of the initial values and constraints of a labeled record type, <see langword="null"/> for none.</param>
    /// <returns>The converted argument; the argument itself when nothing changes.</returns>
    /// <exception cref="XPathException">The argument does not match the type (XPTY0004), an <c>xs:untypedAtomic</c> value is expected to be a namespace-sensitive type (XPTY0004, XPTY0117 from XPath 3.0), or it cannot be cast (FORG0001, FOCA0001, FOCA0003).</exception>
    public static XdmSequence Convert(
        in XdmSequence argument,
        XPathParameterType type,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits = null,
        XPathEvaluationContext? context = null
    )
    {
        // item()* takes every sequence as it is, so a lazy argument is not read here: fn:count, fn:exists, and fn:empty read it themselves.
        if (type is { ItemType: XPathItemType.Item, Occurrence: Occurrence.ZeroOrMore })
        {
            return argument;
        }

        // A kind test or empty-sequence(): the matcher decides, nothing is atomized.
        if (type.Matcher is { } matcher)
        {
            // A function item that is no instance of a function test is coerced to it when the arity agrees (XPath 3.0, 3.1.5.2).
            // A JNode that is not an instance is replaced by the items of its value first (XPath 4.0, Coercion Rules).
            if (!matcher.Matches(argument, source) && matcher.TryReplaceJNodes(argument, source, out var replaced))
            {
                return Convert(replaced, type, source, limits, context);
            }

            return matcher.Matches(argument, source) ? argument
                : type.Alternatives is not null ? ConvertToAlternatives(argument, type, source, limits, context)
                : matcher.TryCoerce(argument, out var coerced) ? coerced
                : matcher.TryCoerceRecord(argument, source, limits, out var record, context) ? record
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        // An atomic type is checked after the atomization, which flattens an array into the values of its members (XPath 3.1, 3.1.5.2).
        if (type.ItemType is not (XPathItemType.Item or XPathItemType.Node))
        {
            if (type.RejectsJNode)
            {
                XPathAtomization.ThrowIfJNode(in argument);
            }

            // A lazy argument of xs:anyAtomicType* is atomized as it is read, so a function that needs its first items only does not drain an unbounded
            // source (#3390); nothing converts there, and the integers of a range are atomic already.
            if (
                type is { ItemType: XPathItemType.AnyAtomic, Occurrence: Occurrence.ZeroOrMore }
                && argument.IsUnreadLazy
            )
            {
                return argument.IsUnreadRange
                    ? argument
                    : XdmSequence.FromLazy(AtomizeIncrementally(argument, type.RejectsJNode, source, limits));
            }

            var atomic = XPathAtomization.Atomize(argument, source, limits);
            return !MatchesOccurrence(atomic.Count, type.Occurrence)
                    ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
                : atomic.IsEmpty ? atomic
                : ConvertAtomic(
                    atomic,
                    atomic.Count,
                    type,
                    context?.UnboundedTemporal == true,
                    type.Xsd11Floating || context?.Xsd11Floating == true || YearNumbering.Xsd11,
                    type.Xsd11Floating || context?.Xsd11Floating == true
                );
        }

        // XPath 4.0, Coercion Rules: a JNode does not match xnode(), so it is replaced by its value. ponytail: every such parameter takes at most one item.
        var value = argument;
        while (type.CoercesJNode && value.Count == 1 && value[0].TryGetJNode(out var jnode))
        {
            value = jnode.Value;
        }

        var count = value.Count;
        if (!MatchesOccurrence(count, type.Occurrence))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (count == 0)
        {
            return value;
        }

        if (type.ItemType == XPathItemType.Node)
        {
            for (var i = 0; i < count; i++)
            {
                if (!value[i].IsNode)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
            }
        }

        return value;
    }

    // XPath 4.0, Coercion Rules, for a choice item type and an enumeration type: an item that is an instance of the type is kept, and any other item is converted to the
    // first alternative that accepts it (an enumeration has the one alternative xs:string, whose result must be one of the listed strings). A type that has atomic alternatives only
    // atomizes first, outside the alternatives, so that an atomization error surfaces as it does for an atomic type. An alternative that rejects the item (XPTY0004, XPTY0117, or
    // a casting error) is skipped; any other error, such as a limit, propagates.
    private static XdmSequence ConvertToAlternatives(
        in XdmSequence argument,
        XPathParameterType type,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits,
        XPathEvaluationContext? context
    )
    {
        var matcher = type.Matcher!;
        var alternatives = type.Alternatives!;
        var converted = new List<XdmItem>(argument.Count);
        for (var i = 0; i < argument.Count; i++)
        {
            var single = XdmSequence.Create(argument[i]);
            if (matcher.Matches(single, source))
            {
                converted.Add(argument[i]);
            }
            else if (type.AtomicOnly)
            {
                var atomic = XPathAtomization.Atomize(single, source, limits);
                for (var j = 0; j < atomic.Count; j++)
                {
                    var value = XdmSequence.Create(atomic[j]);
                    converted.Add(
                        matcher.Matches(value, source)
                            ? atomic[j]
                            : ConvertToAlternative(value, type, matcher, alternatives, source, limits, context)
                    );
                }
            }
            else
            {
                converted.Add(ConvertToAlternative(single, type, matcher, alternatives, source, limits, context));
            }
        }

        return !MatchesOccurrence(converted.Count, type.Occurrence)
                ? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004)
            : converted.Count == 0 ? XdmSequence.Empty
            : XdmSequence.FromOwnedArray(converted.ToArray());
    }

    private static XdmItem ConvertToAlternative(
        in XdmSequence item,
        XPathParameterType type,
        SequenceTypeMatcher matcher,
        XPathParameterType[] alternatives,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits,
        XPathEvaluationContext? context
    )
    {
        foreach (var alternative in alternatives)
        {
            // A labeled record alternative converts a map by the coercion rules of the record type (XPath 4.0, Coercion Rules); a value that is no map is skipped.
            if (alternative.Matcher is { IsLabeledRecord: true } record)
            {
                try
                {
                    if (record.TryCoerceRecord(item, source, limits, out var coerced, context) && coerced.Count == 1)
                    {
                        return coerced[0];
                    }
                }
                catch (XPathException failure) when (RejectsItem(failure, type.AtomicOnly))
                {
                    // This alternative does not accept the item: the next one is tried.
                }

                continue;
            }

            try
            {
                var result = Convert(item, alternative, source, limits, context);
                if (result.Count == 1 && matcher.Matches(XdmSequence.Create(result[0]), source))
                {
                    return result[0];
                }
            }
            catch (XPathException failure) when (RejectsItem(failure, type.AtomicOnly))
            {
                // This alternative does not accept the item: the next one is tried.
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // The errors that say an item does not convert to an alternative; FOTY0013 (the atomization of a function item) only counts when an alternative is not atomic.
    private static bool RejectsItem(XPathException failure, bool atomicOnly)
    {
        var code = failure.Diagnostic.QName;
        return code == XPathErrorCodes.XPTY0004
            || code == XPathErrorCodes.XPTY0117
            || code == XPathErrorCodes.FORG0001
            || code == XPathErrorCodes.FOCA0001
            || code == XPathErrorCodes.FOCA0002
            || code == XPathErrorCodes.FOCA0003
            || (!atomicOnly && code == XPathErrorCodes.FOTY0013);
    }

    private static IEnumerable<XdmItem> AtomizeIncrementally(
        XdmSequence argument,
        bool rejectsJNode,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits
    )
    {
        using var cursor = argument.Open();
        while (cursor.MoveNext())
        {
            var single = XdmSequence.Create(cursor.Current);
            if (rejectsJNode)
            {
                XPathAtomization.ThrowIfJNode(in single);
            }

            var atomic = XPathAtomization.Atomize(single, source, limits);
            for (var i = 0; i < atomic.Count; i++)
            {
                yield return atomic[i];
            }
        }
    }

    private static bool MatchesOccurrence(int count, Occurrence occurrence) =>
        occurrence switch
        {
            Occurrence.ExactlyOne => count == 1,
            Occurrence.ZeroOrOne => count <= 1,
            Occurrence.OneOrMore => count >= 1,
            _ => true,
        };

    private static XdmSequence ConvertAtomic(
        in XdmSequence atomic,
        int count,
        XPathParameterType target,
        bool unboundedTemporal,
        bool xsd11Floating,
        bool xpath40
    )
    {
        if (count == 1)
        {
            var only = atomic[0];
            var converted = ConvertItem(only, target, unboundedTemporal, xsd11Floating, xpath40);
            return converted.TypeId == only.TypeId ? atomic : XdmSequence.Create(converted);
        }

        // Copy on the first change: a sequence that needs no conversion is returned as it is.
        var pool = ArrayPool<XdmItem>.Shared;
        XdmItem[]? items = null;
        try
        {
            for (var i = 0; i < count; i++)
            {
                var item = atomic[i];
                var converted = ConvertItem(item, target, unboundedTemporal, xsd11Floating, xpath40);
                if (items is null)
                {
                    if (converted.TypeId == item.TypeId)
                    {
                        continue;
                    }

                    items = pool.Rent(count);
                    for (var j = 0; j < i; j++)
                    {
                        items[j] = atomic[j];
                    }
                }

                items[i] = converted;
            }

            if (items is null)
            {
                return atomic;
            }

            return XdmSequence.Create(new ReadOnlySpan<XdmItem>(items, 0, count));
        }
        finally
        {
            if (items is not null)
            {
                pool.Return(items, clearArray: true);
            }
        }
    }

    private static XdmItem ConvertItem(
        in XdmItem item,
        XPathParameterType target,
        bool unboundedTemporal,
        bool xsd11Floating,
        bool xpath40
    )
    {
        var itemType = target.ItemType;
        if (itemType == XPathItemType.AnyAtomic)
        {
            return item;
        }

        if (item.Kind == XdmItemKind.UntypedAtomic)
        {
            if (itemType == XPathItemType.UntypedAtomic)
            {
                return item;
            }

            if (target.UntypedError is { } error)
            {
                throw XPathErrors.Exception(error);
            }

            _ = item.TryGetUntypedAtomic(out var lexical);
            if (target.UserCast is { } user)
            {
                // XTTE0790 at the call site: a lexical form outside the user-defined type is the error of the cast.
                var status = user.TryCast(item, null, out var typed, unboundedTemporal, xsd11Floating);
                return status == CastStatus.Ok ? typed : throw XPathErrors.Exception(status.ToErrorCode());
            }

            return itemType == XPathItemType.Numeric
                ? UntypedAtomicCast.Cast(lexical!, XPathItemType.Double, xsd11Floating: xsd11Floating)
                : UntypedAtomicCast.Cast(lexical!, target.AtomicTypeId, unboundedTemporal, xsd11Floating);
        }

        if (Matches(target, item))
        {
            return item;
        }

        return TryPromote(item, target.AtomicTypeId, out var promoted) ? promoted
            : xpath40 && TryDowncastToInteger(item, target.AtomicTypeId, out var integer) ? integer
            : target.Relabels && TryRelabel(item, target.AtomicTypeId, out var relabeled) ? relabeled
            : target.Relabels && TryStringToUri(item, target.AtomicTypeId, out var uri) ? uri
            : target.Relabels && TryImplicitCast(item, target.AtomicTypeId, out var cast) ? cast
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // XPath 4.0, Coercion Rules: an xs:decimal item whose value is integral is cast to xs:integer when that type is required. A value with a fraction stays a type
    // error, so the cast never truncates. An xs:double or xs:float is not downcast: the pinned suite keeps XPTY0004 for it (fn-remove/K-SeqRemoveFunc-26).
    private static bool TryDowncastToInteger(in XdmItem item, XdmTypeId target, out XdmItem converted)
    {
        converted = default;

        // A decimal is normalized: it has no fraction exactly when its scale is not positive.
        return target == XdmTypeId.XsInteger
            && item.TryGetDecimal(out var number)
            && number.Scale <= 0
            && CastingCatalog.Default.Table.TryCast(item, target, out converted) == CastStatus.Ok;
    }

    // XPath 4.0, Coercion Rules, Implicit Casting: any numeric type converts to any other (xs:decimal, xs:float, and xs:double as the required type, which matches exactly), and
    // xs:hexBinary and xs:base64Binary convert to each other. The cast decides the value: a double that is infinity or NaN is no decimal (FOCA0002).
    private static bool TryImplicitCast(in XdmItem item, XdmTypeId target, out XdmItem converted)
    {
        converted = default;
        var numeric = target == XdmTypeId.XsDecimal || target == XdmTypeId.XsFloat || target == XdmTypeId.XsDouble;
        var binary = target == XdmTypes.Get("hexBinary") || target == XdmTypes.Get("base64Binary");
        if (
            !(
                numeric
                    && item.Kind
                        is XdmItemKind.XsInteger
                            or XdmItemKind.XsDecimal
                            or XdmItemKind.XsFloat
                            or XdmItemKind.XsDouble
                || binary
                    && (
                        XdmTypes.IsDerivedFrom(item.TypeId, XdmTypes.Get("hexBinary"))
                        || XdmTypes.IsDerivedFrom(item.TypeId, XdmTypes.Get("base64Binary"))
                    )
            )
        )
        {
            return false;
        }

        var status = CastingCatalog.Default.Table.TryCast(item, target, out converted);
        return status == CastStatus.Ok ? true : throw XPathErrors.Exception(status.ToErrorCode());
    }

    // XPath 4.0, Coercion Rules: an xs:string (or a type derived from it) is cast to xs:anyURI when that type is required; a string that is no URI stays a type error.
    private static bool TryStringToUri(in XdmItem item, XdmTypeId target, out XdmItem converted)
    {
        converted = default;
        return target == XdmTypes.Get("anyURI")
            && XdmTypes.IsDerivedFrom(item.TypeId, XdmTypeId.XsString)
            && CastingCatalog.Default.Table.TryCast(item, target, out converted) == CastStatus.Ok;
    }

    // XPath 4.0, Coercion Rules: an instance of the primitive type that the target derives from takes the target type when its value belongs to it. The cast
    // decides the value space, and an unchanged string value proves that the cast changed the type annotation only (no truncation, no whitespace collapsing).
    private static bool TryRelabel(in XdmItem item, XdmTypeId target, out XdmItem relabeled)
    {
        relabeled = default;
        if (target.Value >= XdmUserTypes.FirstHandle)
        {
            return false;
        }

        var primitive = target;
        var anyAtomic = XdmTypes.Get("anyAtomicType");
        while (XdmTypes.ParentOf(primitive) is var parent && parent != anyAtomic && parent.Value > 0)
        {
            primitive = parent;
        }

        if (
            primitive == target
            || !XdmTypes.IsDerivedFrom(item.TypeId, primitive)
            || CastingCatalog.Default.Table.TryCast(item, target, out var cast) != CastStatus.Ok
            || !string.Equals(StringFunction.OfAtomic(item), StringFunction.OfAtomic(cast), StringComparison.Ordinal)
        )
        {
            return false;
        }

        // A cast to some derived types keeps the annotation of the primitive family, so the target is set here.
        relabeled = cast.WithTypeId(target);
        return true;
    }

    // Subtype substitution: the item keeps its own type when that type is the expected one or derives from it. The numeric pseudo type is
    // the union of the three primitive numeric types, which also covers the integers and the types derived from them.
    private static bool Matches(XPathParameterType target, in XdmItem item) =>
        target.ItemType == XPathItemType.Numeric
            ? item.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble
            : XdmTypes.IsDerivedFrom(item.TypeId, target.AtomicTypeId);

    // Numeric promotion (B.1): float to double, decimal to float or double, with the integers as decimals; URI promotion: anyURI to string.
    private static bool TryPromote(in XdmItem item, XdmTypeId target, out XdmItem promoted)
    {
        promoted = default;
        if (target == XdmTypeId.XsDouble)
        {
            if (NumericPromotion.TryToDouble(item, out var number))
            {
                promoted = XdmItem.FromDouble(number);
            }
        }
        else if (target == XdmTypeId.XsFloat)
        {
            if (NumericPromotion.TryToSingle(item, out var single))
            {
                promoted = XdmItem.FromFloat(single);
            }
        }
        else if (target == XdmTypeId.XsString && item.TryGetAnyUri(out var uri))
        {
            promoted = XdmItem.FromString(uri!);
        }

        return promoted.Kind != XdmItemKind.None;
    }
}
