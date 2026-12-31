namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The preparation that <c>fn:sum</c>, <c>fn:avg</c>, <c>fn:min</c>, and <c>fn:max</c> share (Functions and Operators 1.0, 15.4): an
/// <c>xs:untypedAtomic</c> value is cast to <c>xs:double</c>, and a value that is neither a number nor a duration of one of the two subtypes
/// cannot be added, which is FORG0006. The durations are added through the entries of the arithmetic operator table
/// (<see cref="TemporalAggregation"/>).
/// </summary>
/// <remarks>Limitation: <c>xs:duration</c> has no addition and is FORG0006 here, as the specification defines the sum of the two subtypes only.</remarks>
internal static class AggregateInput
{
    /// <summary>Casts an <c>xs:untypedAtomic</c> value to <c>xs:double</c>.</summary>
    /// <param name="item">The atomic value.</param>
    /// <param name="xsd11Floating">Whether <c>+INF</c> is a double (XPath 4.0).</param>
    /// <returns>The value, cast when it was <c>xs:untypedAtomic</c>.</returns>
    /// <exception cref="XPathException">The lexical form is not an <c>xs:double</c> (FORG0001).</exception>
    public static XdmItem Normalize(in XdmItem item, bool xsd11Floating = false) =>
        item.TryGetUntypedAtomic(out var lexical)
            ? UntypedAtomicCast.Cast(lexical!, XPathItemType.Double, xsd11Floating: xsd11Floating)
            : item;

    /// <summary>Prepares a value that must be a number.</summary>
    /// <param name="item">The atomic value.</param>
    /// <param name="xsd11Floating">Whether <c>+INF</c> is a double (XPath 4.0).</param>
    /// <returns>The number, an <c>xs:untypedAtomic</c> value cast to <c>xs:double</c>.</returns>
    /// <exception cref="XPathException">The lexical form is not an <c>xs:double</c> (FORG0001), or the value is not a number (FORG0006).</exception>
    public static XdmItem Number(in XdmItem item, bool xsd11Floating = false)
    {
        var value = Normalize(in item, xsd11Floating);
        return IsNumber(in value) ? value : throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
    }

    /// <summary>Adds the numbers or the durations of the items in order, with type promotion for the numbers.</summary>
    /// <param name="items">The items, not empty; a node is atomized here.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The sum, in the promoted type, or a duration of the type of the items.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">An item is not a number (FORG0006) or cannot be cast (FORG0001), the sum overflows (FOAR0002 for a number, FODT0002 for a duration), or the durations are of two subtypes (FORG0006).</exception>
    public static XdmItem Sum(ReadOnlySpan<XdmItem> items, XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // The leading nodes of the document model are added as doubles read from their characters: the string value of such a node is
        // xs:untypedAtomic, which is cast to xs:double and added to a double, so no string and no item is created for it.
        var folded = FoldNodes(items, context.Xsd11Floating, out var running);
        if (folded == items.Length)
        {
            return XdmItem.FromDouble(running);
        }

        var total = XdmItem.FromDouble(running);
        var next = folded;
        if (folded == 0)
        {
            var first = XPathAtomization.AtomizeUntyped(items[0]);
            if (TemporalAggregation.IsSummable(first))
            {
                return SumDurations(items, first, context);
            }

            total = Number(first, context.Xsd11Floating);
            next = 1;
        }

        for (var i = next; i < items.Length; i++)
        {
            total = NumericArithmetic.Add(
                total,
                Number(XPathAtomization.AtomizeUntyped(items[i]), context.Xsd11Floating),
                context.Limits
            );
        }

        return total;
    }

    // Adds the doubles of the leading items that are documents, elements, attributes, or text nodes of an XmlDocumentTree, in order; the first
    // value that is not a number raises the cast error as the item by item cast does. Returns the number of items folded, which is zero when
    // the first item is of another kind.
    private static int FoldNodes(ReadOnlySpan<XdmItem> items, bool xsd11Floating, out double total)
    {
        total = 0;
        var count = 0;
        for (; count < items.Length; count++)
        {
            if (
                !items[count].TryGetNode(out var node)
                || node.Node.Tree is not XmlDocumentTree tree
                || node.Kind
                    is not (XdmNodeKind.Document or XdmNodeKind.Element or XdmNodeKind.Attribute or XdmNodeKind.Text)
            )
            {
                break;
            }

            var value = UntypedAtomicCast.ToDouble(tree.GetStringValueSpan(node.Node.Index), xsd11Floating);
            total = count == 0 ? value : total + value;
        }

        return count;
    }

    private static XdmItem SumDurations(ReadOnlySpan<XdmItem> items, XdmItem total, XPathEvaluationContext context)
    {
        for (var i = 1; i < items.Length; i++)
        {
            var item = XPathAtomization.AtomizeUntyped(items[i]);
            // A year-month and a day-time duration, or a duration and a number, have no sum: the operator table has no entry for the pair.
            if (
                !TemporalAggregation.IsSummable(item)
                || !TemporalAggregation.TryApply(ArithmeticOperator.Add, total, item, context, out total)
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
            }
        }

        return total;
    }

    /// <summary>Divides a duration by the count of the items that were added: the average of durations.</summary>
    /// <param name="total">The sum, a duration.</param>
    /// <param name="count">The number of items.</param>
    /// <param name="context">The dynamic context.</param>
    /// <returns>The average, a duration of the type of the sum.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    /// <exception cref="XPathException">The quotient is beyond the range (FODT0002).</exception>
    public static XdmItem DivideDuration(in XdmItem total, int count, XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return TemporalAggregation.TryApply(
            ArithmeticOperator.Divide,
            total,
            XdmItem.FromInteger(count),
            context,
            out var average
        )
            ? average
            : throw XPathErrors.Exception(XPathErrorCodes.FORG0006);
    }

    /// <summary>Determines whether an item is an <c>xs:integer</c>, <c>xs:decimal</c>, <c>xs:float</c>, or <c>xs:double</c>.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> for a number.</returns>
    public static bool IsNumber(in XdmItem item) =>
        item.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble;
}
