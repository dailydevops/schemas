namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Dates;

using System;
using System.Globalization;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Dates and Times module (<c>http://exslt.org/dates-and-times</c>): <c>date-time</c>, <c>date</c>, <c>time</c>,
/// <c>year</c>, <c>leap-year</c>, <c>month-in-year</c>, <c>month-name</c>, <c>month-abbreviation</c>, <c>week-in-year</c>,
/// <c>day-in-year</c>, <c>day-in-month</c>, <c>day-of-week-in-month</c>, <c>day-in-week</c>, <c>day-name</c>, <c>day-abbreviation</c>,
/// <c>hour-in-day</c>, <c>minute-in-hour</c>, <c>second-in-minute</c>, add, <c>add-duration</c>, <c>difference</c>,
/// <c>duration</c>, <c>seconds</c>, and <c>sum</c>.
/// </summary>
/// <remarks>
/// Limitations: <c>format-date</c>, <c>parse-date</c>, <c>week-in-month</c>, and <c>sort</c> are not implemented and raise XPST0017.
/// A function without an argument works on the current local time. A text that is not valid in an accepted format gives NaN for a
/// number function, the empty string for a string function. Years 0001 to 9999 only, see <see cref="ExsltDateValue"/>.
/// <c>week-in-year</c> counts ISO 8601 weeks (the week of the first Thursday is week 1, Monday starts the week), <c>day-in-week</c>
/// counts Sunday as 1. add adds the months first (clamping the day to the month) and then the days and the time; the result
/// has the format of the first argument. <c>difference</c> of two year or year-month values is a number of months, any other
/// difference a number of days and time; both compare in UTC, a value without a zone counting as UTC. <c>seconds</c> of a duration
/// with years or months is NaN, since their length varies.
/// </remarks>
internal sealed class ExsltDateFunction : XPathFunction
{
    private const ExsltDateKind Full = ExsltDateKind.DateTime | ExsltDateKind.Date;
    private const ExsltDateKind Months = Full | ExsltDateKind.YearMonth | ExsltDateKind.Month;
    private const ExsltDateKind Ranged = Full | ExsltDateKind.YearMonth | ExsltDateKind.Year;

    private static readonly XPathParameterType Optional = new(XPathItemType.String, Occurrence.ZeroOrOne);
    private static readonly XPathParameterType Many = new(XPathItemType.AnyAtomic, Occurrence.ZeroOrMore);

    private static readonly string[] MonthNames =
    [
        "January",
        "February",
        "March",
        "April",
        "May",
        "June",
        "July",
        "August",
        "September",
        "October",
        "November",
        "December",
    ];

    private static readonly string[] DayNames =
    [
        "Sunday",
        "Monday",
        "Tuesday",
        "Wednesday",
        "Thursday",
        "Friday",
        "Saturday",
    ];

    private static readonly long EpochTicks = new DateTime(1970, 1, 1).Ticks;

    private readonly Func<XdmSequence[], XdmItem> _body;

    private ExsltDateFunction(
        string name,
        int minimum,
        Func<XdmSequence[], XdmItem> body,
        params XPathParameterType[] parameters
    )
        : base(ExsltDates.Name(name), minimum, parameters.Length, parameters) => _body = body;

    internal static ExsltDateFunction[] Create() =>
        [
            new("date-time", 0, _ => Str(Now().Format(ExsltDateKind.DateTime))),
            new("date", 0, Str(Full, v => v.Format(ExsltDateKind.Date)), Optional),
            new(
                "time",
                0,
                Str(ExsltDateKind.DateTime | ExsltDateKind.Time, v => v.Format(ExsltDateKind.Time)),
                Optional
            ),
            new("year", 0, Num(Ranged, v => v.Local.Year), Optional),
            new("leap-year", 0, LeapYear, Optional),
            new("month-in-year", 0, Num(Months, v => v.Local.Month), Optional),
            new("month-name", 0, Str(Months, v => MonthNames[v.Local.Month - 1]), Optional),
            new("month-abbreviation", 0, Str(Months, v => MonthNames[v.Local.Month - 1].Substring(0, 3)), Optional),
            new("week-in-year", 0, Num(Full, v => WeekInYear(v.Local)), Optional),
            new("day-in-year", 0, Num(Full, v => v.Local.DayOfYear), Optional),
            new("day-in-month", 0, Num(Full | ExsltDateKind.MonthDay | ExsltDateKind.Day, v => v.Local.Day), Optional),
            new("day-of-week-in-month", 0, Num(Full, v => (v.Local.Day - 1) / 7 + 1), Optional),
            new("day-in-week", 0, Num(Full, v => (int)v.Local.DayOfWeek + 1), Optional),
            new("day-name", 0, Str(Full, v => DayNames[(int)v.Local.DayOfWeek]), Optional),
            new("day-abbreviation", 0, Str(Full, v => DayNames[(int)v.Local.DayOfWeek].Substring(0, 3)), Optional),
            new("hour-in-day", 0, Num(ExsltDateKind.DateTime | ExsltDateKind.Time, v => v.Local.Hour), Optional),
            new("minute-in-hour", 0, Num(ExsltDateKind.DateTime | ExsltDateKind.Time, v => v.Local.Minute), Optional),
            new(
                "second-in-minute",
                0,
                Num(ExsltDateKind.DateTime | ExsltDateKind.Time, v =>
                    (double)(v.Local.Ticks % TimeSpan.TicksPerMinute) / TimeSpan.TicksPerSecond
                ),
                Optional
            ),
            new("add", 2, Add, Optional, Optional),
            new("add-duration", 2, AddDuration, Optional, Optional),
            new("difference", 2, Difference, Optional, Optional),
            new("duration", 0, Duration, Optional),
            new("seconds", 0, Seconds, Optional),
            new("sum", 1, Sum, Many),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        invocation.Result = XdmSequence.Create(_body(invocation.Arguments.ToArray()));
        return XPathEvaluationStatus.Ok;
    }

    private static XdmItem Str(string value) => XdmItem.FromString(value);

    private static XdmItem Num(double value) => XdmItem.FromDouble(value);

    private static ExsltDateValue Now()
    {
        var now = DateTimeOffset.Now;
        var zone =
            now.Offset == TimeSpan.Zero
                ? "Z"
                : (now.Offset < TimeSpan.Zero ? "-" : "+")
                    + Math.Abs(now.Offset.Hours).ToString("00", CultureInfo.InvariantCulture)
                    + ":"
                    + Math.Abs(now.Offset.Minutes).ToString("00", CultureInfo.InvariantCulture);
        return ExsltDateValue.Create(ExsltDateKind.DateTime, now.DateTime, zone);
    }

    private static string? Argument(XdmSequence[] arguments, int index) =>
        index < arguments.Length && arguments[index].Count > 0 ? Text(arguments[index][0]) : null;

    private static string? Text(XdmItem item) =>
        (item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text)) ? text : null;

    private static bool TryValue(XdmSequence[] arguments, ExsltDateKind kinds, out ExsltDateValue value)
    {
        if (arguments.Length == 0)
        {
            value = Now();
            return (value.Kind & kinds) != 0;
        }

        return ExsltDateValue.TryParse(Argument(arguments, 0), kinds, out value);
    }

    private static Func<XdmSequence[], XdmItem> Str(ExsltDateKind kinds, Func<ExsltDateValue, string> project) =>
        arguments => Str(TryValue(arguments, kinds, out var value) ? project(value) : string.Empty);

    private static Func<XdmSequence[], XdmItem> Num(ExsltDateKind kinds, Func<ExsltDateValue, double> project) =>
        arguments => Num(TryValue(arguments, kinds, out var value) ? project(value) : double.NaN);

    private static XdmItem LeapYear(XdmSequence[] arguments) =>
        TryValue(arguments, Ranged, out var value)
            ? XdmItem.FromBoolean(DateTime.IsLeapYear(value.Local.Year))
            : Num(double.NaN);

    private static double WeekInYear(DateTime date)
    {
        var weekday = ((int)date.DayOfWeek + 6) % 7;
        var ordinal = date.DayOfYear + 3 - weekday;
        if (ordinal < 1)
        {
            return WeeksInYear(date.Year - 1);
        }

        return ordinal > (DateTime.IsLeapYear(date.Year) ? 366 : 365) ? 1 : (ordinal - 1) / 7 + 1;
    }

    private static int WeeksInYear(int year) => Pivot(year) == 4 || Pivot(year - 1) == 3 ? 53 : 52;

    private static int Pivot(int year) => (year + year / 4 - year / 100 + year / 400) % 7;

    private static XdmItem Add(XdmSequence[] arguments)
    {
        if (
            !ExsltDateValue.TryParse(Argument(arguments, 0), Ranged, out var value)
            || !ExsltDuration.TryParse(Argument(arguments, 1), out var duration)
            || Math.Abs(duration.Months) > 120_000
        )
        {
            return Str(string.Empty);
        }

        try
        {
            var local = value.Local.AddMonths((int)duration.Months).AddTicks(duration.Ticks);
            return Str(ExsltDateValue.Create(value.Kind, local, value.ZoneText).Format());
        }
        catch (ArgumentOutOfRangeException)
        {
            return Str(string.Empty);
        }
    }

    private static XdmItem AddDuration(XdmSequence[] arguments) =>
        ExsltDuration.TryParse(Argument(arguments, 0), out var left)
        && ExsltDuration.TryParse(Argument(arguments, 1), out var right)
        && left.Add(right) is { } sum
            ? Str(sum.Format())
            : Str(string.Empty);

    private static XdmItem Difference(XdmSequence[] arguments)
    {
        if (
            !ExsltDateValue.TryParse(Argument(arguments, 0), Ranged, out var start)
            || !ExsltDateValue.TryParse(Argument(arguments, 1), Ranged, out var end)
        )
        {
            return Str(string.Empty);
        }

        const ExsltDateKind Months = ExsltDateKind.YearMonth | ExsltDateKind.Year;
        if ((start.Kind & Months) != 0 && (end.Kind & Months) != 0)
        {
            long Index(ExsltDateValue value) => value.Local.Year * 12L + value.Local.Month;
            return Str(new ExsltDuration(Index(end) - Index(start), 0).Format());
        }

        return Str(new ExsltDuration(0, end.UtcTicks - start.UtcTicks).Format());
    }

    private static XdmItem Duration(XdmSequence[] arguments)
    {
        double seconds;
        if (arguments.Length == 0)
        {
            seconds = (double)(Now().UtcTicks - EpochTicks) / TimeSpan.TicksPerSecond;
        }
        else if (
            !double.TryParse(Argument(arguments, 0), NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
            || double.IsNaN(seconds)
            || Math.Abs(seconds) > 9e11
        )
        {
            return Str(string.Empty);
        }

        return Str(new ExsltDuration(0, (long)Math.Round(seconds * TimeSpan.TicksPerSecond)).Format());
    }

    private static XdmItem Seconds(XdmSequence[] arguments)
    {
        if (arguments.Length == 0)
        {
            return Num((double)(Now().UtcTicks - EpochTicks) / TimeSpan.TicksPerSecond);
        }

        var text = Argument(arguments, 0);
        if (ExsltDuration.TryParse(text, out var duration))
        {
            return Num(duration.Months != 0 ? double.NaN : (double)duration.Ticks / TimeSpan.TicksPerSecond);
        }

        return Num(
            ExsltDateValue.TryParse(text, Ranged, out var value)
                ? (double)(value.UtcTicks - EpochTicks) / TimeSpan.TicksPerSecond
                : double.NaN
        );
    }

    private static XdmItem Sum(XdmSequence[] arguments)
    {
        var total = new ExsltDuration(0, 0);
        var items = arguments[0];
        if (items.IsEmpty)
        {
            return Str(string.Empty);
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (!ExsltDuration.TryParse(Text(items[i]), out var duration) || total.Add(duration) is not { } sum)
            {
                return Str(string.Empty);
            }

            total = sum;
        }

        return Str(total.Format());
    }
}
