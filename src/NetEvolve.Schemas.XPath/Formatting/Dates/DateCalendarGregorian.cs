namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The proleptic Gregorian calendar (<c>AD</c>, <c>CE</c>, and <c>ISO</c>), with the year numbering of XML Schema 1.1.</summary>
internal sealed class DateCalendarGregorian : DateCalendar
{
    /// <summary>The calendar <c>AD</c> (and <c>CE</c>).</summary>
    internal static readonly DateCalendarGregorian Ad = new("AD");

    /// <summary>The calendar <c>ISO</c>: the Gregorian calendar, named by its own designator.</summary>
    internal static readonly DateCalendarGregorian Iso = new("ISO");

    private DateCalendarGregorian(string designator) => Designator = designator;

    /// <inheritdoc />
    internal override string Designator { get; }

    /// <inheritdoc />
    internal override bool IsGregorian => true;

    /// <inheritdoc />
    internal override bool Supports(long gregorianYear) => true;

    /// <inheritdoc />
    internal override int DaysInMonth(long year, int month) => DaysInGregorianMonth(year, month);

    /// <inheritdoc />
    internal override long ToDays(long year, int month, int day) => DaysFromCivil(year, month, day);

    /// <inheritdoc />
    internal override void FromDays(long days, out long year, out int month, out int day) =>
        CivilFromDays(days, out year, out month, out day);

    /// <summary>Gets the number of days of a month of the proleptic Gregorian calendar.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <returns>The number of days.</returns>
    internal static int DaysInGregorianMonth(long year, int month) =>
        month switch
        {
            2 => year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) ? 29 : 28,
            4 or 6 or 9 or 11 => 30,
            _ => 31,
        };

    /// <summary>Converts a proleptic Gregorian date to the days since 1970-01-01.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <param name="day">The day of the month, starting at 1.</param>
    /// <returns>The days since 1970-01-01.</returns>
    internal static long DaysFromCivil(long year, int month, int day)
    {
        year -= month <= 2 ? 1 : 0;
        var era = (year >= 0 ? year : year - 399) / 400;
        var yearOfEra = year - (era * 400);
        var dayOfYear = ((153 * (month + (month > 2 ? -3 : 9))) + 2) / 5 + day - 1;
        var dayOfEra = (yearOfEra * 365) + (yearOfEra / 4) - (yearOfEra / 100) + dayOfYear;
        return (era * 146097) + dayOfEra - 719468;
    }

    /// <summary>Converts the days since 1970-01-01 to a proleptic Gregorian date.</summary>
    /// <param name="days">The days since 1970-01-01.</param>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <param name="day">The day of the month, starting at 1.</param>
    internal static void CivilFromDays(long days, out long year, out int month, out int day)
    {
        var z = days + 719468;
        var era = (z >= 0 ? z : z - 146096) / 146097;
        var dayOfEra = z - (era * 146097);
        var yearOfEra = (dayOfEra - (dayOfEra / 1460) + (dayOfEra / 36524) - (dayOfEra / 146096)) / 365;
        var dayOfYear = dayOfEra - ((365 * yearOfEra) + (yearOfEra / 4) - (yearOfEra / 100));
        var monthPart = ((5 * dayOfYear) + 2) / 153;
        day = (int)(dayOfYear - (((153 * monthPart) + 2) / 5) + 1);
        month = (int)(monthPart < 10 ? monthPart + 3 : monthPart - 9);
        year = yearOfEra + (era * 400) + (month <= 2 ? 1 : 0);
    }
}
