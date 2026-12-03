namespace NetEvolve.Schemas.Schematron.Xslt.Construction;

using System.Globalization;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The string value of an atomic item, for adjacent atomic values in tree content (XSLT 2.0 section 5.7.2).</summary>
/// <remarks>
/// String, untyped atomic, boolean, integer, decimal, date and time, and duration items convert directly. Every other atomic kind
/// (double, float, the Gregorian kinds, URI, QName, and the binary kinds) converts through the casting table of the XPath package to
/// <c>xs:string</c>, the same route the text sink of the assertion messages takes; an item without a cast to <c>xs:string</c> has no
/// text form and reports a problem instead of a guessed lexical form.
/// </remarks>
internal static class AtomicText
{
    internal static bool TryGet(in XdmItem item, out string text)
    {
        switch (item.Kind)
        {
            case XdmItemKind.XsString:
                _ = item.TryGetString(out var s);
                text = s!;
                return true;
            case XdmItemKind.UntypedAtomic:
                _ = item.TryGetUntypedAtomic(out var u);
                text = u!;
                return true;
            case XdmItemKind.Boolean:
                _ = item.TryGetBoolean(out var b);
                text = b ? "true" : "false";
                return true;
            case XdmItemKind.XsInteger:
                _ = item.TryGetInteger(out var i);
                text = i.ToString(CultureInfo.InvariantCulture);
                return true;
            case XdmItemKind.XsDecimal:
                _ = item.TryGetDecimal(out var d);
                text = d.ToString();
                return true;
            case XdmItemKind.DateTime:
            case XdmItemKind.Date:
            case XdmItemKind.Time:
                _ = item.TryGetDateTime(out var t);
                text = t.ToString();
                return true;
            case XdmItemKind.Duration:
            case XdmItemKind.YearMonthDuration:
            case XdmItemKind.DayTimeDuration:
                _ = item.TryGetDuration(out var u2);
                text = u2.ToString(
                    item.Kind == XdmItemKind.YearMonthDuration ? DurationKind.YearMonth
                    : item.Kind == XdmItemKind.DayTimeDuration ? DurationKind.DayTime
                    : DurationKind.Duration
                );
                return true;
            default:
                return TryCast(in item, out text);
        }
    }

    private static bool TryCast(in XdmItem item, out string text)
    {
        text = string.Empty;
        if (CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var result) != CastStatus.Ok)
        {
            return false;
        }

        _ = result.TryGetString(out var converted);
        text = converted!;
        return true;
    }
}
