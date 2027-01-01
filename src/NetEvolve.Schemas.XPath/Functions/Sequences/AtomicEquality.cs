namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Comparison;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The equality of two atomic values as <c>fn:distinct-values</c>, <c>fn:index-of</c>, and <c>fn:deep-equal</c> use it (Functions and
/// Operators 1.0, 15.1.6, 15.1.3, and 15.3.1): the <c>eq</c> operator, except that two values whose types cannot be compared are
/// different and not an error. Numbers compare by value after type promotion, <c>xs:string</c>, <c>xs:anyURI</c>, and
/// <c>xs:untypedAtomic</c> compare as strings by codepoint, and booleans compare as booleans. Whether NaN equals NaN is the caller's
/// choice: it does in <c>fn:distinct-values</c> and <c>fn:deep-equal</c>, and does not in <c>fn:index-of</c>.
/// </summary>
/// <remarks>
/// <para>
/// Dates, times, dateTimes, and the Gregorian types compare through <see cref="TemporalAggregation.TryCompare"/> with the implicit timezone
/// of the dynamic context, so a value without a timezone is read in that timezone, and a date is different from a dateTime without an
/// error. The three duration types compare by their months and seconds. The hash of a date or time value is the hash of its position on the
/// timeline after the implicit timezone is applied, so it agrees with <c>eq</c> across timezones; the hash of a duration is the hash of its
/// months and seconds. Without a context, a date or time value is equal to another only by its representation.
/// </para>
/// <para>
/// Limitation: the hash of a number is the hash of the <c>xs:float</c> it rounds to, so that values that promotion makes equal collide
/// (when the compared values hold no <c>xs:float</c> and no <c>xs:double</c>, integers and decimals hash by their exact value instead);
/// a decimal that lies on a rounding boundary of <c>xs:float</c> and <c>xs:double</c> can in theory be equal to a float without the
/// same hash, and is then kept as a distinct value.
/// </para>
/// </remarks>
internal static class AtomicEquality
{
    private const int NaNHash = 0x7FF8;

    /// <summary>Gets the comparer of <see cref="AreEqual"/> with NaN equal to NaN, the one <c>fn:distinct-values</c> uses.</summary>
    /// <param name="context">The dynamic context, which gives the implicit timezone.</param>
    /// <param name="collation">The collation that compares the strings, <see langword="null"/> for the codepoint collation.</param>
    /// <param name="exactNumbers"><see langword="true"/> when the values hold no <c>xs:float</c> and no <c>xs:double</c>, so that integers and decimals hash by their exact value.</param>
    /// <param name="exactComparison"><see langword="true"/> for the rule of XPath 4.0, under which numbers of different types are equal only when their exact values are.</param>
    /// <returns>The comparer.</returns>
    public static IEqualityComparer<XdmItem> CreateDistinctComparer(
        XPathEvaluationContext context,
        XPathCollation? collation = null,
        bool exactNumbers = false,
        bool exactComparison = false
    ) => new Comparer(context, collation, exactNumbers, exactComparison);

    /// <summary>Determines whether two atomic values are equal.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <param name="nanEqual">Whether NaN is equal to NaN.</param>
    /// <param name="context">The dynamic context, which gives the implicit timezone.</param>
    /// <param name="collation">The collation that compares the strings, <see langword="null"/> for the codepoint collation.</param>
    /// <param name="exactComparison"><see langword="true"/> for the rule of XPath 4.0, under which numbers of different types are equal only when their exact values are.</param>
    /// <returns><see langword="true"/> when the values are equal; <see langword="false"/> for values that are different or that cannot be compared, and for nodes.</returns>
    public static bool AreEqual(
        in XdmItem left,
        in XdmItem right,
        bool nanEqual,
        XPathEvaluationContext? context = null,
        XPathCollation? collation = null,
        bool exactComparison = false
    )
    {
        var family = FamilyOf(left);
        if (family != FamilyOf(right))
        {
            return false;
        }

        switch (family)
        {
            case Family.Numeric:
                var leftNaN = IsNaN(in left);
                var rightNaN = IsNaN(in right);
                return leftNaN || rightNaN ? nanEqual && leftNaN && rightNaN
                    : exactComparison ? NumericComparison.CompareExact(ComparisonRelation.Equal, left, right)
                    : NumericComparison.Compare(ComparisonRelation.Equal, left, right);
            case Family.Text:
                return collation is null || ReferenceEquals(collation, CodepointCollation.Instance)
                    ? string.Equals(TextOf(in left), TextOf(in right), StringComparison.Ordinal)
                    : collation.AreEqual(TextOf(in left), TextOf(in right));
            case Family.Boolean:
                _ = left.TryGetBoolean(out var a);
                _ = right.TryGetBoolean(out var b);
                return a == b;
            case Family.Duration:
                if (left.IsBeyondCap || right.IsBeyondCap)
                {
                    _ = left.TryGetBigDuration(out var bigLeft);
                    _ = right.TryGetBigDuration(out var bigRight);
                    return bigLeft.Equals(bigRight);
                }

                _ = left.TryGetDuration(out var x);
                _ = right.TryGetDuration(out var y);
                return x.Equals(y);
            case Family.Temporal:
                // Without a context there is no implicit timezone to read a value in, so the representation decides.
                return context is null
                    ? left.Equals(right)
                    : TemporalAggregation.TryCompare(
                        ComparisonRelation.Equal,
                        in left,
                        in right,
                        context,
                        out var holds
                    ) && holds;
            case Family.Binary:
                // XPath 4.0 compares xs:hexBinary and xs:base64Binary values by their octets, whatever the type.
                return left.TryGetBinary(out var leftOctets)
                    && right.TryGetBinary(out var rightOctets)
                    && (exactComparison || left.Kind == right.Kind)
                    && leftOctets.Equals(rightOctets);
            case Family.Other:
                return left.Equals(right);
            default:
                return false;
        }
    }

    /// <summary>Gets a hash code that is the same for every value that <see cref="AreEqual"/> finds equal, NaN included.</summary>
    /// <param name="item">The value.</param>
    /// <param name="implicitTimezoneMinutes">The implicit timezone in minutes from UTC.</param>
    /// <param name="collation">The collation whose equality the strings follow, <see langword="null"/> for the codepoint collation.</param>
    /// <param name="exactNumbers"><see langword="true"/> when no <c>xs:float</c> and no <c>xs:double</c> is among the values that are compared, so that an integer or a decimal hashes by its exact value.</param>
    /// <param name="xsd11">Whether the years are numbered by XML Schema 1.1, which XPath 4.0 follows; the same setting that <see cref="AreEqual"/> reads from its context.</param>
    /// <returns>The hash code.</returns>
    public static int HashCode(
        in XdmItem item,
        int implicitTimezoneMinutes = 0,
        XPathCollation? collation = null,
        bool exactNumbers = false,
        bool xsd11 = false
    )
    {
        switch (FamilyOf(item))
        {
            case Family.Numeric:
                if (exactNumbers && TryExactHash(in item, out var exact))
                {
                    return exact;
                }

                _ = NumericPromotion.TryToDouble(item, out var number);
                if (double.IsNaN(number))
                {
                    return NaNHash;
                }

                if (number == 0)
                {
                    return 0;
                }

                var narrow = (float)number;
                return float.IsInfinity(narrow) ? number.GetHashCode() : ((double)narrow).GetHashCode();
            case Family.Text:
                return collation is null || ReferenceEquals(collation, CodepointCollation.Instance)
                    ? StringComparer.Ordinal.GetHashCode(TextOf(in item))
                    : collation.GetHashCode(TextOf(in item));
            case Family.Boolean:
                _ = item.TryGetBoolean(out var truth);
                return truth ? 1 : 2;
            case Family.Duration:
                if (item.IsBeyondCap)
                {
                    _ = item.TryGetBigDuration(out var big);
                    return big.GetHashCode();
                }

                _ = item.TryGetDuration(out var duration);
                return duration.GetHashCode();
            case Family.Temporal:
                // Equal instants have equal decimals, so a value beyond the cap hashes like the capped value it may equal.
                if (item.IsBeyondCap)
                {
                    _ = item.TryGetBigTemporal(out var bigMoment);
                    return TemporalValues.Instant(in bigMoment, implicitTimezoneMinutes, xsd11).GetHashCode();
                }

                _ = item.TryGetTemporal(out var moment);
                return TemporalValues.Instant(in moment, implicitTimezoneMinutes, xsd11).GetHashCode();
            case Family.Binary:
                _ = item.TryGetBinary(out var octets);
                return octets.GetHashCode();
            default:
                return item.GetHashCode();
        }
    }

    // Integers and decimals that are equal have the same normalized decimal, so its hash tells equal values apart where the float hash does not.
    private static bool TryExactHash(in XdmItem item, out int hash)
    {
        if (item.TryGetDecimal(out var number))
        {
            hash = number.GetHashCode();
            return true;
        }

        if (item.TryGetBigInteger(out var integer))
        {
            hash = new XsdDecimal(integer, 0).GetHashCode();
            return true;
        }

        hash = 0;
        return false;
    }

    private static bool IsNaN(in XdmItem item) =>
        (item.TryGetDouble(out var wide) && double.IsNaN(wide))
        || (item.TryGetFloat(out var narrow) && float.IsNaN(narrow));

    private static string TextOf(in XdmItem item) =>
        item.TryGetString(out var text) ? text!
        : item.TryGetUntypedAtomic(out var untyped) ? untyped!
        : item.TryGetAnyUri(out var uri) ? uri!
        : string.Empty;

    private static Family FamilyOf(in XdmItem item) =>
        item.Kind switch
        {
            XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble =>
                Family.Numeric,
            XdmItemKind.XsString or XdmItemKind.UntypedAtomic or XdmItemKind.AnyUri => Family.Text,
            XdmItemKind.Boolean => Family.Boolean,
            XdmItemKind.Duration or XdmItemKind.YearMonthDuration or XdmItemKind.DayTimeDuration => Family.Duration,
            >= XdmItemKind.DateTime and <= XdmItemKind.GMonth => Family.Temporal,
            XdmItemKind.HexBinary or XdmItemKind.Base64Binary => Family.Binary,
            XdmItemKind.None or XdmItemKind.Node or XdmItemKind.JNode => Family.None,
            _ => Family.Other,
        };

    private enum Family
    {
        None,
        Numeric,
        Text,
        Boolean,
        Duration,
        Temporal,
        Binary,
        Other,
    }

    private sealed class Comparer(
        XPathEvaluationContext context,
        XPathCollation? collation,
        bool exactNumbers,
        bool exactComparison
    ) : IEqualityComparer<XdmItem>
    {
        public bool Equals(XdmItem x, XdmItem y) =>
            AreEqual(in x, in y, nanEqual: true, context, collation, exactComparison);

        public int GetHashCode(XdmItem obj) =>
            HashCode(in obj, context.ImplicitTimezoneMinutes, collation, exactNumbers, YearNumbering.Xsd11);
    }
}
