namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;

using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// A parsed date/time string of the EXSLT Dates and Times module: the eight lexical formats of <c>xs:dateTime</c>, <c>xs:date</c>,
/// <c>xs:time</c>, <c>xs:gYearMonth</c>, <c>xs:gYear</c>, <c>xs:gMonth</c>, <c>xs:gMonthDay</c>, and <c>xs:gDay</c>.
/// </summary>
/// <remarks>
/// Limitations: the years 0001 to 9999 (four digits, no sign) are supported, the fraction of a second has the 100 ns precision of
/// <see cref="DateTime"/> (further digits are dropped), and the hour 24 is not accepted. A missing month or day is 1, a missing
/// time is midnight; a gMonthDay is read in the leap year 2000.
/// </remarks>
internal readonly struct ExsltDateValue
{
    private const string Zone = "(Z|[+-](?:0\\d|1[0-4]):[0-5]\\d)?";
    private const string Seconds = "([0-5]\\d(?:\\.\\d+)?)";
    private const string Time = "([01]\\d|2[0-3]):([0-5]\\d):" + Seconds;

    private static readonly (ExsltDateKind Kind, Regex Pattern)[] Patterns =
    [
        (ExsltDateKind.DateTime, Create("(\\d{4})-(\\d\\d)-(\\d\\d)T" + Time)),
        (ExsltDateKind.Date, Create("(\\d{4})-(\\d\\d)-(\\d\\d)")),
        (ExsltDateKind.Time, Create(Time)),
        (ExsltDateKind.YearMonth, Create("(\\d{4})-(\\d\\d)")),
        (ExsltDateKind.Year, Create("(\\d{4})")),
        (ExsltDateKind.Month, Create("--(\\d\\d)(?:--)?")),
        (ExsltDateKind.MonthDay, Create("--(\\d\\d)-(\\d\\d)")),
        (ExsltDateKind.Day, Create("---(\\d\\d)")),
    ];

    private ExsltDateValue(ExsltDateKind kind, DateTime local, string zone)
    {
        Kind = kind;
        Local = local;
        ZoneText = zone;
    }

    /// <summary>Gets the lexical format.</summary>
    internal ExsltDateKind Kind { get; }

    /// <summary>Gets the date and the time of day as written (a missing part has its default).</summary>
    internal DateTime Local { get; }

    /// <summary>Gets the time zone as written: empty, <c>Z</c>, or <c>+hh:mm</c>.</summary>
    internal string ZoneText { get; }

    /// <summary>Gets the point in time in UTC ticks; a value without a zone counts as UTC.</summary>
    internal long UtcTicks => Local.Ticks - Offset().Ticks;

    /// <summary>Parses a date/time string.</summary>
    /// <param name="text">The text.</param>
    /// <param name="accepted">The formats the caller accepts.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when the text is valid and in an accepted format.</returns>
    internal static bool TryParse(string? text, ExsltDateKind accepted, out ExsltDateValue value)
    {
        value = default;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        foreach (var (kind, pattern) in Patterns)
        {
            if ((kind & accepted) == 0)
            {
                continue;
            }

            var match = pattern.Match(text);
            if (match.Success)
            {
                return TryBuild(kind, match, out value);
            }
        }

        return false;
    }

    /// <summary>Creates a value of the date/time kind from ticks of local time.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="local">The local time.</param>
    /// <param name="zone">The zone text.</param>
    /// <returns>The value.</returns>
    internal static ExsltDateValue Create(ExsltDateKind kind, DateTime local, string zone) => new(kind, local, zone);

    /// <summary>Formats the value in its own format, without the parts the format does not have.</summary>
    /// <returns>The lexical form.</returns>
    internal string Format() => Format(Kind);

    /// <summary>Formats the value as the given kind; a part the value lacks is not invented.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The lexical form.</returns>
    internal string Format(ExsltDateKind kind)
    {
        var builder = new StringBuilder();
        var invariant = CultureInfo.InvariantCulture;
        switch (kind)
        {
            case ExsltDateKind.DateTime:
                _ = builder.Append(Local.ToString("yyyy-MM-ddT", invariant)).Append(FormatTime());
                break;
            case ExsltDateKind.Date:
                _ = builder.Append(Local.ToString("yyyy-MM-dd", invariant));
                break;
            case ExsltDateKind.Time:
                _ = builder.Append(FormatTime());
                break;
            case ExsltDateKind.YearMonth:
                _ = builder.Append(Local.ToString("yyyy-MM", invariant));
                break;
            default:
                _ = builder.Append(Local.ToString("yyyy", invariant));
                break;
        }

        return builder.Append(ZoneText).ToString();
    }

    private string FormatTime()
    {
        var text = Local.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        var fraction = Local.Ticks % TimeSpan.TicksPerSecond;
        return fraction == 0
            ? text
            : text + "." + fraction.ToString("0000000", CultureInfo.InvariantCulture).TrimEnd('0');
    }

    private TimeSpan Offset()
    {
        if (ZoneText.Length < 6)
        {
            return TimeSpan.Zero;
        }

        var hours = Digits(1);
        var minutes = Digits(4);
        var offset = new TimeSpan(hours, minutes, 0);
        return ZoneText[0] == '-' ? -offset : offset;
    }

    private int Digits(int index) => (ZoneText[index] - '0') * 10 + (ZoneText[index + 1] - '0');

    private static Regex Create(string body) =>
        new("^" + body + Zone + "$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static bool TryBuild(ExsltDateKind kind, Match match, out ExsltDateValue value)
    {
        value = default;
        var groups = match.Groups;
        var year = 2000;
        var month = 1;
        var day = 1;
        var time = TimeSpan.Zero;
        var index = 1;
        var invariant = CultureInfo.InvariantCulture;
        if (kind is not (ExsltDateKind.Time or ExsltDateKind.Month or ExsltDateKind.MonthDay or ExsltDateKind.Day))
        {
            year = int.Parse(groups[index++].Value, invariant);
        }

        if (kind is not (ExsltDateKind.Time or ExsltDateKind.Year or ExsltDateKind.Day))
        {
            month = int.Parse(groups[index++].Value, invariant);
        }

        if (kind is ExsltDateKind.DateTime or ExsltDateKind.Date or ExsltDateKind.MonthDay or ExsltDateKind.Day)
        {
            day = int.Parse(groups[index++].Value, invariant);
        }

        if (kind is ExsltDateKind.DateTime or ExsltDateKind.Time)
        {
            var hours = int.Parse(groups[index++].Value, invariant);
            var minutes = int.Parse(groups[index++].Value, invariant);
            var seconds = decimal.Parse(groups[index++].Value, NumberStyles.AllowDecimalPoint, invariant);
            time = new TimeSpan(hours, minutes, 0) + TimeSpan.FromTicks((long)(seconds * TimeSpan.TicksPerSecond));
        }

        if (year < 1 || month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        var zone = groups[index].Value;
        value = new ExsltDateValue(kind, new DateTime(year, month, day).Add(time), zone);
        return true;
    }
}
