namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The order of two atomic values as <c>fn:compare</c> of Functions and Operators 4.0 defines it, which <c>fn:min</c>, <c>fn:max</c>, and
/// <c>fn:index-of</c> (contextual equality) use as well. Strings, URIs, and untyped values compare in the collation; numbers compare
/// exactly, with NaN equal to itself and less than any other number; booleans, binary values (by their octets), date and time values of
/// one type (in the implicit timezone when they have none), durations (months first, then seconds), and QNames (namespace, then local
/// name, by codepoint) have an order too. Values of different families have none.
/// </summary>
internal static class Xpath4Comparison
{
    /// <summary>Compares two atomic values.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <param name="context">The dynamic context, which gives the implicit timezone.</param>
    /// <param name="collation">The collation that compares the strings.</param>
    /// <param name="order">-1, 0, or 1; zero when the values cannot be compared.</param>
    /// <returns><see langword="false"/> when the values cannot be compared.</returns>
    public static bool TryCompare(
        in XdmItem left,
        in XdmItem right,
        XPathEvaluationContext context,
        XPathCollation collation,
        out int order
    )
    {
        order = 0;
        if (TryGetText(in left, out var a))
        {
            if (!TryGetText(in right, out var b))
            {
                return false;
            }

            order = Math.Sign(collation.Compare(a, b));
            return true;
        }

        if (AggregateInput.IsNumber(in left))
        {
            if (!AggregateInput.IsNumber(in right))
            {
                return false;
            }

            order = Math.Sign(CompareNumbers(in left, in right));
            return true;
        }

        if (left.TryGetBoolean(out var truth))
        {
            if (!right.TryGetBoolean(out var other))
            {
                return false;
            }

            order = truth.CompareTo(other);
            return true;
        }

        if (left.TryGetBinary(out var octets))
        {
            if (!right.TryGetBinary(out var others))
            {
                return false;
            }

            order = Math.Sign(octets.AsSpan().SequenceCompareTo(others.AsSpan()));
            return true;
        }

        if (left.TryGetQName(out var name))
        {
            if (!right.TryGetQName(out var second))
            {
                return false;
            }

            var byNamespace = CodepointComparison.Compare(
                name!.Name.NamespaceName ?? string.Empty,
                second!.Name.NamespaceName ?? string.Empty
            );
            order = Math.Sign(
                byNamespace != 0
                    ? byNamespace
                    : CodepointComparison.Compare(
                        name.Name.LocalName ?? string.Empty,
                        second.Name.LocalName ?? string.Empty
                    )
            );
            return true;
        }

        if (left.TryGetBigDuration(out var duration))
        {
            if (!right.TryGetBigDuration(out var longer))
            {
                return false;
            }

            var byMonths = duration.Months.CompareTo(longer.Months);
            order = Math.Sign(byMonths != 0 ? byMonths : duration.Seconds.CompareTo(longer.Seconds));
            return true;
        }

        // The date and time types compare with their own type only.
        if (left.Kind is < XdmItemKind.DateTime or > XdmItemKind.GMonth || left.Kind != right.Kind)
        {
            return false;
        }

        order = Math.Sign(
            Instant(in left, context.ImplicitTimezoneMinutes, YearNumbering.Xsd11)
                .CompareTo(Instant(in right, context.ImplicitTimezoneMinutes, YearNumbering.Xsd11))
        );
        return true;
    }

    /// <summary>Determines whether an item is a float or a double NaN.</summary>
    /// <param name="item">The item.</param>
    /// <returns><see langword="true"/> for NaN.</returns>
    public static bool IsNaN(in XdmItem item) =>
        (item.TryGetDouble(out var wide) && double.IsNaN(wide))
        || (item.TryGetFloat(out var narrow) && float.IsNaN(narrow));

    internal static bool TryGetText(in XdmItem item, out string text)
    {
        var found =
            item.TryGetString(out var value) || item.TryGetUntypedAtomic(out value) || item.TryGetAnyUri(out value);
        text = value!;
        return found;
    }

    // No promotion to double, which would merge 0.1 and 0.1e0: a double that meets a decimal or an integer is compared by its exact value.
    private static int CompareNumbers(in XdmItem left, in XdmItem right)
    {
        var leftFloating = left.Kind is XdmItemKind.XsFloat or XdmItemKind.XsDouble;
        var rightFloating = right.Kind is XdmItemKind.XsFloat or XdmItemKind.XsDouble;
        _ = NumericPromotion.TryToDouble(left, out var a);
        _ = NumericPromotion.TryToDouble(right, out var b);

        if (leftFloating && rightFloating)
        {
            return a.CompareTo(b);
        }

        if (leftFloating && (double.IsInfinity(a) || double.IsNaN(a)))
        {
            return a > 0 ? 1 : -1;
        }

        if (rightFloating && (double.IsInfinity(b) || double.IsNaN(b)))
        {
            return b > 0 ? -1 : 1;
        }

        return left.TryGetBigInteger(out var i) && right.TryGetBigInteger(out var j)
            ? i.CompareTo(j)
            : MapKeys.Exact(in left).CompareTo(MapKeys.Exact(in right));
    }

    private static XsdDecimal Instant(in XdmItem item, int implicitTimezoneMinutes, bool xsd11)
    {
        if (item.IsBeyondCap)
        {
            _ = item.TryGetBigTemporal(out var big);
            return TemporalValues.Instant(in big, implicitTimezoneMinutes, xsd11);
        }

        _ = item.TryGetTemporal(out var value);
        return TemporalValues.Instant(in value, implicitTimezoneMinutes, xsd11);
    }
}
