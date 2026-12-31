namespace NetEvolve.Schemas.XPath.Formatting.Dates;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Formatting.Integers;

/// <summary>
/// Writes a date, a time, or a date and time in the markers of a <see cref="DatePicture"/>: the components of a <see cref="DateCalendar"/>
/// (Gregorian, Old Style, Buddhist Era, or Anno Hegirae), with the names of the months and the days, the day period marker, and the era of a <see cref="DateNames"/> table (English by default), and the time zone as an offset. The integer
/// presentation is written by <see cref="IntegerFormatter"/>. The output does not depend on the culture; the time zone data of the platform is used only for the place.
/// </summary>
/// <remarks>
/// Limitations: the numbers are written by the integer formatter, whose words and ordinals are English. The week of the year, the week of the month, and the day of the week follow
/// the ISO 8601 rules (Monday is the first day) in every calendar, applied to the year and the month of the calendar. The year is written without its sign, the era says whether it is
/// before the common era. A time zone name is the abbreviation of the zone of the place (<see cref="DatePlace"/>), otherwise the offset in the form
/// <c>GMT+hh:mm</c> (<c>GMT</c> for UTC), which the specification permits.
/// </remarks>
internal static class DateFormatter
{
    // The components of a time and of a date; a date and time has all of them, the time zone belongs to every type.
    private const string TimeComponents = "HhPmsf";
    private const string DateComponents = "YMDdFWwCE";

    /// <summary>Formats a value.</summary>
    /// <param name="value">The value.</param>
    /// <param name="picture">The parsed picture.</param>
    /// <param name="calendar">The calendar of the components of the date.</param>
    /// <param name="names">The name tables of the language.</param>
    /// <param name="xslt20">Whether the XSLT 2.0 error codes apply.</param>
    /// <param name="zoneName">The abbreviated name of the time zone of the place, written by the name presentation instead of the offset.</param>
    /// <param name="exactYear">The year of a value beyond the cap, whose <paramref name="value"/> holds the year of the 400-year cycle; Gregorian calendars only.</param>
    /// <param name="xpath4">
    /// Whether the XPath 4.0 rules apply: the <c>AD</c>, <c>CE</c>, and <c>OS</c> calendars number the years without a year zero, a week
    /// belongs to the month of its Thursday, and a time zone name that is unknown is the offset without <c>GMT</c>.
    /// </param>
    /// <param name="plainOffset">Whether the place is a known country code: an offset without a name is written without <c>GMT</c>, as under XPath 4.0.</param>
    /// <returns>The text.</returns>
    /// <exception cref="Errors.XPathException">A component is not available for the type of the value (FOFD1350, XTDE1350).</exception>
    public static string Format(
        in XsdDateTime value,
        DatePicture picture,
        DateCalendar calendar,
        DateNames names,
        bool xslt20,
        string? zoneName = null,
        BigInteger? exactYear = null,
        bool xpath4 = false,
        bool plainOffset = false
    )
    {
        long days = 0,
            year = 0;
        int month = 0,
            day = 0;
        if (value.Kind != XsdDateTimeKind.Time)
        {
            days = DateCalendarGregorian.DaysFromCivil(value.Year, value.Month, value.Day);
            if (calendar.IsGregorian)
            {
                (year, month, day) = (value.Year, value.Month, value.Day);
            }
            else
            {
                calendar.FromDays(days, out year, out month, out day);
            }
        }

        // XSD numbers the years with a year zero; historians do not, so year 0 is 1 BC.
        var historical = xpath4 && calendar.Designator is "AD" or "OS";
        var builder = new StringBuilder();
        foreach (var part in picture.Parts)
        {
            if (part is string literal)
            {
                _ = builder.Append(literal);
                continue;
            }

            var marker = (DatePicture.Marker)part;
            if (!IsAvailable(value.Kind, marker.Component))
            {
                throw DateFormatErrors.ComponentNotAvailable(xslt20, marker.Component, TypeName(value.Kind));
            }

            _ = builder.Append(
                marker.Component switch
                {
                    'Y' or 'E' when historical => Write(
                        in value,
                        marker,
                        calendar,
                        names,
                        days,
                        year <= 0 ? year - 1 : year,
                        month,
                        day,
                        zoneName,
                        exactYear is { Sign: <= 0 } ? exactYear - 1 : exactYear
                    ),
                    'w' when xpath4 && IsInNextMonth(calendar, days, year, month, day) => Number(1, marker),
                    'Z'
                        when (xpath4 || plainOffset)
                            && zoneName is null
                            && value.TimezoneOffsetMinutes is { } and not 0 => Zone(
                        value.TimezoneOffsetMinutes,
                        marker,
                        null,
                        prefixName: false
                    ),
                    _ => Write(in value, marker, calendar, names, days, year, month, day, zoneName, exactYear),
                }
            );
        }

        return builder.ToString();
    }

    private static bool IsAvailable(XsdDateTimeKind kind, char component) =>
        component is 'Z' or 'z'
        || kind == XsdDateTimeKind.DateTime
        || (kind == XsdDateTimeKind.Date ? DateComponents : TimeComponents).AsSpan().IndexOf(component) >= 0;

    private static string TypeName(XsdDateTimeKind kind) =>
        kind switch
        {
            XsdDateTimeKind.Date => "xs:date",
            XsdDateTimeKind.Time => "xs:time",
            _ => "xs:dateTime",
        };

    private static string Write(
        in XsdDateTime value,
        DatePicture.Marker marker,
        DateCalendar calendar,
        DateNames names,
        long days,
        long year,
        int month,
        int day,
        string? zoneName,
        BigInteger? exactYear
    )
    {
        switch (marker.Component)
        {
            case 'Y':
                return Year(exactYear ?? year, marker);
            case 'M':
                return marker.Name != DatePicture.NameStyle.None
                    ? Name(calendar.Months(names)[month - 1], calendar.MonthAbbreviations(names)?[month - 1], marker)
                    : Number(month, marker);
            case 'D':
                return Number(day, marker);
            case 'd':
                return Number(days - calendar.ToDays(year, 1, 1) + 1, marker);
            case 'F':
                var weekday = DayOfWeek(days);
                return marker.Name != DatePicture.NameStyle.None
                    ? Name(names.Days[weekday - 1], names.DayAbbreviations[weekday - 1], marker)
                    : Number(weekday, marker);
            case 'W':
                return Number(WeekOfYear(calendar, days, year), marker);
            case 'w':
                return Number(WeekOfMonth(calendar, days, day), marker);
            case 'H':
                return Number(value.Hour, marker);
            case 'h':
                return Number(value.Hour % 12 == 0 ? 12 : value.Hour % 12, marker);
            case 'P':
                return Name(names.DayPeriods[value.Hour < 12 ? 0 : 1], null, marker);
            case 'm':
                return Number(value.Minute, marker);
            case 's':
                return Number(WholeSeconds(value), marker);
            case 'f':
                return Fraction(value, marker);
            case 'E':
                return Name(calendar.Era(exactYear is { } exact ? exact.Sign : year, names), null, marker);
            case 'C':
                return Name(calendar.Designator, null, marker);
            default:
                return Zone(value.TimezoneOffsetMinutes, marker, zoneName);
        }
    }

    private static string Number(long value, DatePicture.Marker marker) =>
        Pad(IntegerFormatter.Format(value, marker.Integer!), marker);

    // A letter or roman numeral is padded with spaces on the right to the minimum width.
    private static string Pad(string text, DatePicture.Marker marker) =>
        marker.Integer!.Sequence
            is IntegerSequence.AlphaLower
                or IntegerSequence.AlphaUpper
                or IntegerSequence.RomanLower
                or IntegerSequence.RomanUpper
                or IntegerSequence.Alphabet
            ? text.PadRight(marker.Min)
            : text;

    // The year is written without its sign; a digit pattern with two or more digit signs and no width modifier keeps the rightmost digits.
    private static string Year(BigInteger year, DatePicture.Marker marker)
    {
        var magnitude = BigInteger.Abs(year);
        var picture = marker.Integer!;
        var max = marker.Max;
        if (!marker.HasWidth && picture.DigitSigns >= 2)
        {
            max = picture.DigitSigns;
        }

        // A maximum of at least as many digits as the year has keeps every digit, so the power is never computed for it. A small power
        // is cheaper than the string that counts the digits, which only a maximum beyond the digits of a long needs.
        if (
            picture.Sequence
                is not (IntegerSequence.WordsLower or IntegerSequence.WordsUpper or IntegerSequence.WordsTitle)
            && max > 0
            && (max < 20 || max < magnitude.ToString(CultureInfo.InvariantCulture).Length)
        )
        {
            magnitude %= BigInteger.Pow(10, max);
        }

        return Pad(IntegerFormatter.Format(magnitude, picture), marker);
    }

    // The digits of the fraction. The digit pattern gives the minimum (its mandatory digit signs) and the maximum (all its digit signs,
    // when there are at least two); a width modifier widens both. Digits past the maximum are cut, and zeros past the minimum are dropped.
    private static string Fraction(in XsdDateTime value, DatePicture.Marker marker)
    {
        Span<char> seconds = stackalloc char[64];
        var text = DecimalText.Format(value.Second, seconds);
        var dot = text.IndexOf('.');
        var digits = dot < 0 ? "0" : text.Slice(dot + 1).ToString();
        var pattern = marker.Fraction;
        var mandatory = pattern?.Mandatory ?? 1;
        int min = mandatory,
            max = pattern is { Total: >= 2 } ? pattern.Total : 0;
        if (marker.HasWidth)
        {
            min = Math.Max(mandatory, marker.Min);
            max = marker.Max > 0 ? Math.Max(marker.Max, mandatory) : 0;
        }

        if (max > 0 && digits.Length > max)
        {
            digits = digits.Substring(0, max);
        }

        var end = digits.Length;
        while (end > min && digits[end - 1] == '0')
        {
            end--;
        }

        digits = digits.Substring(0, end).PadRight(min, '0');
        var zero = pattern?.Zero ?? marker.Integer!.ZeroDigit;
        if (pattern is null && marker.Integer!.Sequence != IntegerSequence.Decimal)
        {
            zero = '0';
        }

        // ASCII digits without a grouping separator are written as they are.
        if (zero == '0' && pattern is null or { Separators.Count: 0 })
        {
            return digits;
        }

        var builder = new StringBuilder(digits.Length * 2);
        for (var i = 0; i < digits.Length; i++)
        {
            if (i > 0 && pattern?.SeparatorBefore(i) is { } separator)
            {
                _ = builder.Append(separator);
            }

            _ = builder.Append(char.ConvertFromUtf32(zero + digits[i] - '0'));
        }

        return builder.ToString();
    }

    private static long WholeSeconds(in XsdDateTime value)
    {
        Span<char> seconds = stackalloc char[64];
        var text = DecimalText.Format(value.Second, seconds);
        var dot = text.IndexOf('.');
        var whole = 0L;
        foreach (var c in dot < 0 ? text : text.Slice(0, dot))
        {
            whole = (whole * 10) + (c - '0');
        }

        return whole;
    }

    // A name longer than the maximum width is replaced by its abbreviation (the first three letters when the table has none) and cut
    // to the width; the case modifier applies last.
    private static string Name(string name, string? abbreviation, DatePicture.Marker marker)
    {
        if (marker.Max > 0 && name.Length > marker.Max)
        {
            name = abbreviation ?? name.Substring(0, Math.Min(3, name.Length));
            if (name.Length > marker.Max)
            {
                name = name.Substring(0, marker.Max);
            }
        }

        return marker.Name switch
        {
            DatePicture.NameStyle.Upper => DateCasing.Upper(name),
            DatePicture.NameStyle.Lower => DateCasing.Lower(name),
            _ => name,
        };
    }

    private static string Zone(int? offset, DatePicture.Marker marker, string? zoneName, bool prefixName = true)
    {
        if (offset is not { } minutes)
        {
            return marker.Military ? "J" : string.Empty;
        }

        var prefix =
            marker.Component == 'z' || (prefixName && marker.Name != DatePicture.NameStyle.None) ? "GMT" : string.Empty;
        if (marker.Name != DatePicture.NameStyle.None && zoneName is not null)
        {
            return marker.Name == DatePicture.NameStyle.Lower ? DateCasing.Lower(zoneName) : zoneName;
        }

        if (marker.Name != DatePicture.NameStyle.None && minutes == 0)
        {
            return "GMT";
        }

        if (marker.Military && minutes % 60 == 0 && Math.Abs(minutes) <= 12 * 60)
        {
            return MilitaryZone(minutes / 60);
        }

        if (marker.Traditional && minutes == 0 && marker.Component == 'Z')
        {
            return "Z";
        }

        var pattern = marker.Name != DatePicture.NameStyle.None ? DatePicture.ZonePattern.Parse("01:01") : marker.Zone!;
        return prefix + Offset(minutes, pattern);
    }

    // Z for UTC, A to I and K to M for +1 to +12 (J is local time), N to Y for -1 to -12.
    private static string MilitaryZone(int hours) =>
        hours switch
        {
            0 => "Z",
            > 0 and <= 9 => ((char)('A' + hours - 1)).ToString(),
            > 9 => ((char)('K' + hours - 10)).ToString(),
            _ => ((char)('N' - hours - 1)).ToString(),
        };

    private static string Offset(int minutes, DatePicture.ZonePattern pattern)
    {
        var magnitude = Math.Abs(minutes);
        var builder = new StringBuilder(10);
        _ = builder.Append(minutes < 0 ? '-' : '+');
        AppendDigits(builder, magnitude / 60, pattern.HoursWidth, pattern.Zero);
        if (magnitude % 60 != 0 || pattern.MinutesRequired)
        {
            _ = builder.Append(pattern.Separator);
            AppendDigits(builder, magnitude % 60, 2, pattern.Zero);
        }

        return builder.ToString();
    }

    private static void AppendDigits(StringBuilder builder, int value, int width, int zero)
    {
        var digits = value.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        foreach (var c in digits)
        {
            _ = builder.Append(char.ConvertFromUtf32(zero + c - '0'));
        }
    }

    // Monday is 1 and Sunday is 7; 1970-01-01 was a Thursday.
    private static int DayOfWeek(long days) => (int)((((days % 7) + 7 + 3) % 7) + 1);

    // Week 1 of a year is the first week, starting on Monday, with at least four days in the year (the ISO 8601 rule); the days before it
    // belong to the last week of the previous year, and the days from the first Monday of the next year's week 1 on belong to week 1.
    private static long FirstWeekStart(DateCalendar calendar, long year)
    {
        var start = calendar.ToDays(year, 1, 1);
        var weekday = DayOfWeek(start);
        return start - (weekday - 1) + (weekday <= 4 ? 0 : 7);
    }

    private static long WeekOfYear(DateCalendar calendar, long days, long year)
    {
        var start = FirstWeekStart(calendar, year);
        if (days < start)
        {
            return (start - FirstWeekStart(calendar, year - 1)) / 7;
        }

        return days >= FirstWeekStart(calendar, year + 1) ? 1 : ((days - start) / 7) + 1;
    }

    // Whether the Thursday of the week of a day lies in the next month, so the week is week 1 of that month.
    private static bool IsInNextMonth(DateCalendar calendar, long days, long year, int month, int day) =>
        day - DayOfWeek(days) + 4 > calendar.DaysInMonth(year, month);

    // Week 1 of a month is the first week, starting on Monday, with at least four days in the month; the days before it belong to the
    // last week of the previous month.
    private static long WeekOfMonth(DateCalendar calendar, long days, int day)
    {
        var first = DayOfWeek(days - day + 1);
        var start = 8 - first >= 4 ? 2 - first : 9 - first;
        if (day >= start)
        {
            return ((day - start) / 7) + 1;
        }

        var lastOfPrevious = days - day;
        calendar.FromDays(lastOfPrevious, out _, out _, out var previousDay);
        return WeekOfMonth(calendar, lastOfPrevious, previousDay);
    }
}
