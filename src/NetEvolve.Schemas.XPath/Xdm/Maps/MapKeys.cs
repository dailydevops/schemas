namespace NetEvolve.Schemas.XPath.Xdm.Maps;

using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The equality of two map keys, <c>op:same-key</c> (Functions and Operators 3.1, 17.1.1), and the hash that agrees with it: both go
/// through the same canonical form, so two keys that are the same key always have the same hash.
/// </summary>
/// <remarks>
/// <para>
/// Numbers are the same key when they are mathematically equal (compared as exact decimals, without a lossy promotion to double),
/// and NaN is the same key as NaN. <c>xs:string</c>,
/// <c>xs:untypedAtomic</c>, and <c>xs:anyURI</c> are one group compared by codepoint. Two date and time values of the same type are the
/// same key when they have the same instant and either both or neither have a timezone, so a value without a timezone is never the same
/// key as a value with one (the implicit timezone plays no part). The three duration types are compared by their months and seconds,
/// binary values by octets (and, before XPath 4.0, by type), and QNames by their expanded names. Limitation: comparing and hashing a date and time key that has a timezone allocates (the timeline value is a decimal); a key without a timezone does not. Values of different families are different keys.
/// </para>
/// </remarks>
internal static class MapKeys
{
    private const int NaNHash = 0x7FF8;

    /// <summary>Determines whether two atomic values are the same key, by the year numbering of the expression that runs.</summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <returns><see langword="true"/> when the keys are the same key.</returns>
    public static bool SameKey(in XdmItem left, in XdmItem right) => SameKey(in left, in right, YearNumbering.Xsd11);

    /// <summary>Determines whether two atomic values are the same key.</summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <param name="xsd11">
    /// Whether the years of a date and time key with a timezone are numbered by XML Schema 1.1, which XPath 4.0 follows: the year 0 exists and -1 precedes it.
    /// For XPath 3.1 and lower, which follow XML Schema 1.0, -1 precedes 1.
    /// </param>
    /// <returns><see langword="true"/> when the keys are the same key.</returns>
    public static bool SameKey(in XdmItem left, in XdmItem right, bool xsd11)
    {
        if (left.IsBeyondCap || right.IsBeyondCap)
        {
            return SameBeyondCap(in left, in right, xsd11);
        }

        if (left.TryGetTemporal(out var a))
        {
            return right.TryGetTemporal(out var b) && left.Kind == right.Kind && SameMoment(in a, in b, xsd11);
        }

        if (left.TryGetDuration(out var x))
        {
            return right.TryGetDuration(out var y) && x.Equals(y);
        }

        if (left.TryGetBinary(out var p))
        {
            // XPath 4.0 compares an xs:hexBinary and an xs:base64Binary key by their octets; XPath 3.1 keeps the types apart.
            return right.TryGetBinary(out var q) && (xsd11 || left.Kind == right.Kind) && p.Equals(q);
        }

        if (left.TryGetQName(out var m))
        {
            return right.TryGetQName(out var n) && m!.Equals(n);
        }

        return IsNumeric(in left) && IsNumeric(in right)
            ? SameNumber(in left, in right)
            : AtomicEquality.AreEqual(in left, in right, nanEqual: true);
    }

    // One of the keys is beyond the cap. Only a date or time with a timezone can then equal a key within the cap.
    private static bool SameBeyondCap(in XdmItem left, in XdmItem right, bool xsd11)
    {
        if (left.TryGetBigTemporal(out var a))
        {
            return right.TryGetBigTemporal(out var b)
                && left.Kind == right.Kind
                && a.TimezoneOffsetMinutes.HasValue == b.TimezoneOffsetMinutes.HasValue
                && TemporalValues.Instant(in a, 0, xsd11).CompareTo(TemporalValues.Instant(in b, 0, xsd11)) == 0;
        }

        return left.TryGetBigDuration(out var x) && right.TryGetBigDuration(out var y) && x.Equals(y);
    }

    private static bool IsNumeric(in XdmItem item) =>
        item.Kind is XdmItemKind.XsInteger or XdmItemKind.XsDecimal or XdmItemKind.XsFloat or XdmItemKind.XsDouble;

    // Numbers are the same key only when they are mathematically equal: no promotion to double, which would merge 0.1 and 0.1e0.
    private static bool SameNumber(in XdmItem left, in XdmItem right)
    {
        var leftFloat = left.Kind is XdmItemKind.XsFloat or XdmItemKind.XsDouble;
        var rightFloat = right.Kind is XdmItemKind.XsFloat or XdmItemKind.XsDouble;
        if (leftFloat && rightFloat)
        {
            // A float widens to double exactly, so the doubles decide; NaN is the same key as NaN.
            _ = NumericPromotion.TryToDouble(left, out var a);
            _ = NumericPromotion.TryToDouble(right, out var b);
            return a == b || (double.IsNaN(a) && double.IsNaN(b));
        }

        if (leftFloat || rightFloat)
        {
            var number = leftFloat ? left : right;
            _ = NumericPromotion.TryToDouble(number, out var d);
            // NaN and the infinities equal no decimal or integer.
            return !double.IsNaN(d) && !double.IsInfinity(d) && Exact(in left).CompareTo(Exact(in right)) == 0;
        }

        return left.TryGetInteger(out var i) && right.TryGetInteger(out var j)
            ? i == j
            : Exact(in left).CompareTo(Exact(in right)) == 0;
    }

    /// <summary>Gets the exact value of a number that is neither NaN nor infinite.</summary>
    /// <param name="item">The number.</param>
    /// <returns>The value as a decimal, without rounding.</returns>
    internal static XsdDecimal Exact(in XdmItem item)
    {
        if (item.TryGetDecimal(out var number))
        {
            return number;
        }

        if (item.TryGetInteger(out var integer))
        {
            return new XsdDecimal(integer, 0);
        }

        _ = NumericPromotion.TryToDouble(item, out var promoted);
        return DecimalArithmetic.FromDouble(promoted).Value;
    }

    private static bool SameMoment(in XsdDateTime a, in XsdDateTime b, bool xsd11)
    {
        var zoned = a.TimezoneOffsetMinutes.HasValue;
        if (zoned != b.TimezoneOffsetMinutes.HasValue)
        {
            return false;
        }

        // Without a timezone the fields decide and nothing is allocated; with one, both values go to the timeline.
        return zoned
            ? TemporalValues.Instant(in a, 0, xsd11).CompareTo(TemporalValues.Instant(in b, 0, xsd11)) == 0
            : a.Equals(b);
    }

    private static int MomentHash(in XsdDateTime value, bool xsd11) =>
        value.TimezoneOffsetMinutes.HasValue
            ? unchecked(((int)value.Kind * 31) + TemporalValues.Instant(in value, 0, xsd11).GetHashCode())
            : value.GetHashCode();

    /// <summary>Gets the hash of a key by the year numbering of the expression that runs.</summary>
    /// <param name="key">The key.</param>
    /// <returns>The hash code.</returns>
    public static int Hash(in XdmItem key) => Hash(in key, YearNumbering.Xsd11);

    /// <summary>Gets the hash of a key; the same for every key that <see cref="SameKey(in XdmItem, in XdmItem, bool)"/> finds the same.</summary>
    /// <param name="key">The key.</param>
    /// <param name="xsd11">Whether the years are numbered by XML Schema 1.1; the setting that <see cref="SameKey(in XdmItem, in XdmItem, bool)"/> compares by.</param>
    /// <returns>The hash code.</returns>
    public static int Hash(in XdmItem key, bool xsd11)
    {
        if (key.IsBeyondCap)
        {
            return BeyondCapHash(in key, xsd11);
        }

        if (key.TryGetTemporal(out var value))
        {
            return MomentHash(in value, xsd11);
        }

        if (key.TryGetDuration(out var duration))
        {
            return duration.GetHashCode();
        }

        if (key.TryGetBinary(out var binary))
        {
            return xsd11 ? binary.GetHashCode() : unchecked(((int)key.Kind * 31) + binary.GetHashCode());
        }

        if (key.Kind is XdmItemKind.XsFloat or XdmItemKind.XsDouble)
        {
            return FloatingHash(in key);
        }

        if (key.TryGetDecimal(out _) || key.TryGetInteger(out _))
        {
            // The same exact value SameNumber compares, so keys that are the same key share the hash.
            return Exact(in key).GetHashCode();
        }

        return key.TryGetQName(out var name) ? name!.GetHashCode() : AtomicEquality.HashCode(in key, xsd11: xsd11);
    }

    // The hashes of SameBeyondCap: that of a date or time is the one of MomentHash, on the timeline of any width.
    private static int BeyondCapHash(in XdmItem key, bool xsd11)
    {
        if (!key.TryGetBigTemporal(out var value))
        {
            _ = key.TryGetBigDuration(out var duration);
            return duration.GetHashCode();
        }

        return value.TimezoneOffsetMinutes.HasValue
            ? unchecked(((int)value.Kind * 31) + TemporalValues.Instant(in value, 0, xsd11).GetHashCode())
            : value.GetHashCode();
    }

    private static int FloatingHash(in XdmItem key)
    {
        _ = NumericPromotion.TryToDouble(key, out var number);
        if (double.IsNaN(number))
        {
            return NaNHash;
        }

        // The infinities equal no decimal or integer, so the double hash is enough; zero of either sign is one key.
        return double.IsInfinity(number) ? number.GetHashCode() : Exact(in key).GetHashCode();
    }
}
