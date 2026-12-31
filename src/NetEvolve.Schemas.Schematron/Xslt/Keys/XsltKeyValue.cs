namespace NetEvolve.Schemas.Schematron.Xslt.Keys;

using System;
using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Decimals.Arithmetic;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.Temporal;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Turns a key value into the text that the index compares with ordinal equality: the codepoint collation for strings, and the value
/// equality of <c>eq</c> for numbers, booleans, dates and times, durations, and QNames (XSLT 2.0 section 16.3). A node is atomized
/// first. A string, an untyped value, and an <c>xs:anyURI</c> compare as strings; every numeric type compares as one number; a
/// string never equals a number. A date and time type is keyed by its type and its position on the timeline, the same position that
/// <c>eq</c> compares; the three duration types are keyed by their months and seconds; a QName by its local name and namespace.
/// </summary>
/// <remarks>
/// Limitations: numbers other than <c>xs:integer</c> compare as <c>xs:double</c>, so two values that differ only beyond the 53 bits of a
/// double are one key; a date or time value without a timezone is read in UTC, the implicit timezone of the evaluation context that
/// this package never changes; the types NOTATION, hexBinary, base64Binary, and function items are not key values and are reported as
/// not supported.
/// </remarks>
internal static class XsltKeyValue
{
    // The largest magnitude below which every integral double has an exact long value.
    private const double ExactIntegerLimit = 9007199254740992d;

    /// <summary>Converts an item to its key text.</summary>
    /// <param name="item">The item; a node is atomized.</param>
    /// <param name="key">The key text when the result is <see cref="XsltKeyValueStatus.Ok"/>.</param>
    /// <returns>The status.</returns>
    internal static XsltKeyValueStatus TryGetKey(in XdmItem item, out string key) => TryGetKey(in item, false, out key);

    /// <summary>Converts an item to its key text.</summary>
    /// <param name="item">The item; a node is atomized.</param>
    /// <param name="stringKeys">
    /// <see langword="true"/> under a binding with XPath 1.0 compatibility: every value is keyed by its <c>string()</c> form, so the
    /// number 2 and the string <c>2</c> are one key (XSLT 1.0 section 12.2).
    /// </param>
    /// <param name="key">The key text when the result is <see cref="XsltKeyValueStatus.Ok"/>.</param>
    /// <returns>The status.</returns>
    /// <param name="atomicEqual">
    /// <see langword="true"/> under the <c>xslt4</c> binding: values are keyed as <c>fn:atomic-equal</c> compares them (XSLT 4.0 draft).
    /// Numbers are keyed by their exact value, NaN equals NaN, and a date or time value with a time zone never equals one without.
    /// </param>
    internal static XsltKeyValueStatus TryGetKey(
        in XdmItem item,
        bool stringKeys,
        out string key,
        bool atomicEqual = false
    )
    {
        key = string.Empty;
        if (stringKeys)
        {
            return TryGetStringKey(in item, out key);
        }

        if (item.TryGetNode(out var node))
        {
            return TryGetKey(node.TypedValue(), false, out key, atomicEqual);
        }

        if (item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text))
        {
            key = $"S{text}";
            return XsltKeyValueStatus.Ok;
        }

        if (atomicEqual && TryGetExactNumber(in item, out key))
        {
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetInteger(out var integer))
        {
            key = $"N{integer.ToString(CultureInfo.InvariantCulture)}";
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetBoolean(out var boolean))
        {
            key = boolean ? "B1" : "B0";
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetTemporal(out var moment))
        {
            // The kind is part of the key because a date never equals a dateTime; the instant is the one that eq compares.
            // The years are numbered by the language version of the expression that asks for the key (#3566). Under atomic-equal the implicit timezone is not used, so a value with a timezone and one without never share a key.
            var zone = atomicEqual ? (moment.TimezoneOffsetMinutes.HasValue ? "Z" : "L") : string.Empty;
            key = $"T{(int)item.Kind}{zone}:{TemporalValues.Instant(in moment, 0, YearNumbering.Xsd11).ToString()}";
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetDuration(out var duration))
        {
            // The three duration types compare by months and seconds alone, so P1Y equals P12M and P1D equals PT24H.
            key = $"D{duration.Months.ToString(CultureInfo.InvariantCulture)}:{duration.Seconds.ToString()}";
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetQName(out var name))
        {
            // The prefix does not count; a local name has no brace, so the pair is unambiguous.
            key = "Q" + name!.Name.LocalName + "{" + name.Name.NamespaceName;
            return XsltKeyValueStatus.Ok;
        }

        return item.Kind switch
        {
            XdmItemKind.XsDecimal when item.TryGetDecimal(out var number) => Number(
                DecimalArithmetic.ToDouble(number),
                out key
            ),
            XdmItemKind.XsDouble when item.TryGetDouble(out var number) => Number(number, out key),
            XdmItemKind.XsFloat when item.TryGetFloat(out var number) => Number(number, out key),
            _ => XsltKeyValueStatus.Unsupported,
        };
    }

    // The exact value of a number as its canonical decimal text, so that no two different values share a key; the infinities and NaN
    // are keys of their own, and NaN equals NaN (fn:atomic-equal).
    private static bool TryGetExactNumber(in XdmItem item, out string key)
    {
        key = string.Empty;
        switch (item.Kind)
        {
            case XdmItemKind.XsInteger:
            case XdmItemKind.XsDecimal:
                if (item.TryGetBigInteger(out var integer))
                {
                    key = "N" + integer.ToString(CultureInfo.InvariantCulture);
                    return true;
                }

                if (item.TryGetDecimal(out var number))
                {
                    key = "N" + number.ToString();
                    return true;
                }

                return false;
            case XdmItemKind.XsDouble when item.TryGetDouble(out var wide):
                key = ExactDouble(wide);
                return true;
            case XdmItemKind.XsFloat when item.TryGetFloat(out var narrow):
                key = ExactDouble(narrow);
                return true;
            default:
                return false;
        }
    }

    private static string ExactDouble(double value)
    {
        if (double.IsNaN(value))
        {
            return "NNaN";
        }

        if (double.IsInfinity(value))
        {
            return value > 0 ? "NINF" : "N-INF";
        }

        return "N" + DecimalArithmetic.FromDouble(value).Value.ToString();
    }

    // The string value of a node, and the canonical string of an atomic value through the casting table.
    private static XsltKeyValueStatus TryGetStringKey(in XdmItem item, out string key)
    {
        key = string.Empty;
        if (item.TryGetNode(out var node))
        {
            key = $"S{node.StringValue()}";
            return XsltKeyValueStatus.Ok;
        }

        if (item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text))
        {
            key = $"S{text}";
            return XsltKeyValueStatus.Ok;
        }

        if (CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var cast) != CastStatus.Ok)
        {
            return XsltKeyValueStatus.Unsupported;
        }

        _ = cast.TryGetString(out text);
        key = $"S{text}";
        return XsltKeyValueStatus.Ok;
    }

    private static XsltKeyValueStatus Number(double number, out string key)
    {
        key = string.Empty;
        if (double.IsNaN(number))
        {
            return XsltKeyValueStatus.NeverEqual;
        }

        // An integral value takes the text of the xs:integer of the same value, so 1, 1.0, and 1e0 are one key.
        key =
            "N"
            + (
                Math.Abs(number) < ExactIntegerLimit && number == Math.Floor(number)
                    ? ((long)number).ToString(CultureInfo.InvariantCulture)
                    : number.ToString("R", CultureInfo.InvariantCulture)
            );
        return XsltKeyValueStatus.Ok;
    }
}
