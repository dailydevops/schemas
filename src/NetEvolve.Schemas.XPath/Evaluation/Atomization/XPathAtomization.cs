namespace NetEvolve.Schemas.XPath.Evaluation.Atomization;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Atomization (XPath 2.0, 2.4.2) and effective boolean value (2.4.3): the two operations every operator and function shares.</summary>
/// <remarks>
/// An array atomizes to the atomized values of its members; any other function item has no typed value (FOTY0013) and no effective boolean value (FORG0006). Singletons and the empty sequence take allocation-free fast paths. A node yields the typed value of its annotation source: zero, one, or several items. The effective boolean value covers the
/// families the data model carries today, so a type without a rule (for example a date) raises FORG0006.
/// </remarks>
internal static class XPathAtomization
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Atomizes a sequence with the untyped default: nodes yield <c>xs:untypedAtomic</c> or <c>xs:string</c> values.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The atomic sequence; the input itself when it holds no node.</returns>
    public static XdmSequence Atomize(in XdmSequence sequence) => Atomize(sequence, UntypedAnnotationSource.Instance);

    /// <summary>Atomizes a sequence: atomic values pass through, and nodes yield their typed value, so annotated nodes keep their type.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <param name="source">The annotation source that supplies typed values.</param>
    /// <param name="limits">The limits whose recursion depth bounds the nesting of arrays; the defaults when <see langword="null"/>.</param>
    /// <returns>The atomic sequence; the input itself when it holds no node.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">Arrays are nested deeper than the recursion depth allows (<see cref="XPathLimitErrors.RecursionDepthExceeded"/>).</exception>
    public static XdmSequence Atomize(
        in XdmSequence sequence,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits = null
    )
    {
        ArgumentNullException.ThrowIfNull(source);

        var count = sequence.Count;
        if (count == 0)
        {
            return sequence;
        }

        if (count == 1)
        {
            var only = sequence[0];
            if (only.Kind is XdmItemKind.Function or XdmItemKind.JNode)
            {
                return AtomizeItems(sequence, source, limits);
            }

            return only.IsNode ? AtomizeNode(only, source) : sequence;
        }

        // Every item is checked, because a function item has no typed value wherever it stands in the sequence; an array is expanded.
        var work = false;
        for (var i = 0; i < count; i++)
        {
            var item = sequence[i];
            if (item.Kind is XdmItemKind.Function or XdmItemKind.JNode)
            {
                return AtomizeItems(sequence, source, limits);
            }

            work |= item.IsNode;
        }

        if (!work)
        {
            return sequence;
        }

        // A typed source can yield zero or several items for one node (list types, nilled elements), so the result length is not known.
        if (!ReferenceEquals(source, UntypedAnnotationSource.Instance))
        {
            return AtomizeItems(sequence, source, limits);
        }

        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            var item = sequence[i];
            items[i] = item.IsNode ? AtomizeNode(item, source)[0] : item;
        }

        return XdmSequence.FromOwnedArray(items);
    }

    /// <summary>Atomizes one item with the untyped default: a node yields its <c>xs:untypedAtomic</c> or <c>xs:string</c> value, an atomic value passes through.</summary>
    /// <param name="item">The item, not a function item.</param>
    /// <returns>The atomic value.</returns>
    internal static XdmItem AtomizeUntyped(in XdmItem item) =>
        item.IsNode ? AtomizeNode(item, UntypedAnnotationSource.Instance)[0]
        : item.IsJNode ? AtomizeJNodeUntyped(in item)
        : item;

    /// <summary>Raises an error when the sequence holds a JNode: a JNode is no map key (decision 4 of #3011).</summary>
    /// <param name="sequence">The sequence.</param>
    /// <exception cref="XPathException">The sequence holds a JNode (XPTY0004).</exception>
    internal static void ThrowIfJNode(in XdmSequence sequence)
    {
        for (var i = 0; i < sequence.Count; i++)
        {
            if (sequence[i].IsJNode)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }

    // A JNode that stands for exactly one atomic value; the aggregates read one item per item, so any other length is an error.
    private static XdmItem AtomizeJNodeUntyped(in XdmItem item)
    {
        _ = item.TryGetJNode(out var jnode);
        var atomic = Atomize(jnode.Value, UntypedAnnotationSource.Instance);
        return atomic.Count == 1 ? atomic[0] : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    /// <summary>Computes the effective boolean value of items in a span; the same rules as for a sequence.</summary>
    /// <param name="items">The items.</param>
    /// <returns>The value.</returns>
    /// <exception cref="XPathException">The operand has no effective boolean value (FORG0006).</exception>
    internal static bool EffectiveBooleanValue(ReadOnlySpan<XdmItem> items)
    {
        if (items.IsEmpty)
        {
            return false;
        }

        if (items[0].IsGNode)
        {
            return true;
        }

        return items.Length > 1
            ? throw XPathErrors.Exception(XPathErrorCodes.FORG0006)
            : EffectiveBooleanValue(XdmSequence.Create(items[0]));
    }

    /// <summary>Computes the effective boolean value of a sequence.</summary>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The value: <see langword="false"/> for the empty sequence, <see langword="true"/> when a node comes first, and the rule of the type for a single atomic value.</returns>
    /// <exception cref="XPathException">The operand has no effective boolean value (FORG0006).</exception>
    public static bool EffectiveBooleanValue(in XdmSequence sequence)
    {
        var count = sequence.Count;
        if (count == 0)
        {
            return false;
        }

        var item = sequence[0];
        if (item.IsGNode)
        {
            return true;
        }

        if (count > 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
        }

        // Each family is tried in turn; a failed accessor falls through to the next one.
        if (item.TryGetBoolean(out var boolean))
        {
            return boolean;
        }

        if (item.TryGetString(out var text))
        {
            return text!.Length > 0;
        }

        if (item.TryGetUntypedAtomic(out var untyped))
        {
            return untyped!.Length > 0;
        }

        if (item.TryGetAnyUri(out var uri))
        {
            return uri!.Length > 0;
        }

        if (item.TryGetInteger(out var integer))
        {
            return integer != 0;
        }

        if (item.TryGetDouble(out var number))
        {
            return number != 0 && !double.IsNaN(number);
        }

        if (item.TryGetFloat(out var single))
        {
            return single != 0 && !float.IsNaN(single);
        }

        if (item.TryGetDecimal(out var dec))
        {
            return dec.Sign != 0;
        }

        throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
    }

    // XPath 3.1, 2.4.2: an array atomizes to the atomized values of its members, in order; any other function item has no typed value.
    private static XdmSequence AtomizeItems(
        in XdmSequence sequence,
        IXdmTypeAnnotationSource source,
        XPathLimits? limits
    )
    {
        var items = default(XdmItemList);
        try
        {
            AppendAtomized(sequence, source, ref items, limits ?? XPathLimits.Default, 1);
            return items.Count == 0 ? XdmSequence.Empty : XdmSequence.FromOwnedArray(items.Items.ToArray());
        }
        finally
        {
            items.Dispose();
        }
    }

    private static void AppendAtomized(
        in XdmSequence sequence,
        IXdmTypeAnnotationSource source,
        ref XdmItemList items,
        XPathLimits limits,
        int depth
    )
    {
        limits.ThrowIfTooDeep(depth, NoLocation);
        var count = sequence.Count;
        for (var i = 0; i < count; i++)
        {
            var item = sequence[i];
            if (item.IsJNode)
            {
                // The atomized value of a JNode is the atomized value of its jvalue (XPath 4.0, Atomization).
                _ = item.TryGetJNode(out var jnode);
                AppendAtomized(jnode.Value, source, ref items, limits, depth + 1);
                continue;
            }

            if (item.Kind != XdmItemKind.Function)
            {
                if (item.IsNode)
                {
                    var typed = AtomizeNode(item, source);
                    for (var t = 0; t < typed.Count; t++)
                    {
                        items.Add(typed[t]);
                    }
                }
                else
                {
                    items.Add(item);
                }
            }
            else if (XdmArray.TryGet(item, out var array))
            {
                for (var member = 0; member < array!.Size; member++)
                {
                    AppendAtomized(array[member], source, ref items, limits, depth + 1);
                }
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOTY0013);
            }
        }
    }

    private static XdmSequence AtomizeNode(in XdmItem item, IXdmTypeAnnotationSource source)
    {
        _ = item.TryGetNode(out var node);
        if (ReferenceEquals(source, UntypedAnnotationSource.Instance))
        {
            return XdmSequence.Create(node.TypedValue(source));
        }

        if (source.TryGetTypedValues(node, out var values))
        {
            return values;
        }

        // An element with element-only content has no typed value (XDM, FOTY0012); the untyped default applies to every other node.
        return source.HasTypedValue(node)
            ? XdmSequence.Create(node.TypedValue(source))
            : throw XPathErrors.Exception(XPathErrorCodes.FOTY0012);
    }
}
