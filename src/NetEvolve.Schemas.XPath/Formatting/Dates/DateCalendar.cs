namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// A calendar of the date and time formatting (Functions and Operators 3.1, 9.8.4.3): the conversion between a day number and the year,
/// the month, and the day of the calendar, and the names that the calendar adds. The day number counts the days since 1970-01-01 of the
/// proleptic Gregorian calendar, so every calendar shares the day of the week. The algorithms are hand-written integer arithmetic and do
/// not use the calendar classes of the base class library, so the results are identical on every target framework.
/// </summary>
internal abstract class DateCalendar
{
    /// <summary>The largest magnitude of a Gregorian year that the conversions of the non-Gregorian calendars accept without overflow.</summary>
    protected const long MaximumYear = 1_000_000_000_000L;

    /// <summary>Gets the designator that the component <c>C</c> writes.</summary>
    internal abstract string Designator { get; }

    /// <summary>Gets a value indicating whether the calendar is the proleptic Gregorian calendar (the fields of the value are used as they are).</summary>
    internal virtual bool IsGregorian => false;

    /// <summary>Gets the number of months of a year; every supported calendar has 12.</summary>
    /// <param name="year">The year of the calendar.</param>
    /// <returns>The number of months.</returns>
    internal virtual int MonthsInYear(long year) => 12;

    /// <summary>Gets the number of days of a month.</summary>
    /// <param name="year">The year of the calendar.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <returns>The number of days.</returns>
    internal abstract int DaysInMonth(long year, int month);

    /// <summary>Converts a date of the calendar to a day number.</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <param name="day">The day of the month, starting at 1.</param>
    /// <returns>The days since 1970-01-01 of the proleptic Gregorian calendar.</returns>
    internal abstract long ToDays(long year, int month, int day);

    /// <summary>Converts a day number to a date of the calendar.</summary>
    /// <param name="days">The days since 1970-01-01 of the proleptic Gregorian calendar.</param>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, starting at 1.</param>
    /// <param name="day">The day of the month, starting at 1.</param>
    internal abstract void FromDays(long days, out long year, out int month, out int day);

    /// <summary>Gets whether the conversions are exact for a Gregorian year; beyond the range the formatting falls back to the Gregorian calendar.</summary>
    /// <param name="gregorianYear">The year of the value.</param>
    /// <returns><see langword="true"/> when the calendar converts a date of that year.</returns>
    internal virtual bool Supports(long gregorianYear) => gregorianYear is >= -MaximumYear and <= MaximumYear;

    /// <summary>Gets the month names: the table of the language unless the calendar has names of its own.</summary>
    /// <param name="names">The name table of the language.</param>
    /// <returns>The 12 names.</returns>
    internal virtual string[] Months(DateNames names) => names.Months;

    /// <summary>Gets the abbreviations of the month names, or <see langword="null"/> when the first three letters stand for them.</summary>
    /// <param name="names">The name table of the language.</param>
    /// <returns>The 12 abbreviations, or <see langword="null"/>.</returns>
    internal virtual string[]? MonthAbbreviations(DateNames names) => names.MonthAbbreviations;

    /// <summary>Gets the name of the era of a year.</summary>
    /// <param name="year">The year of the calendar.</param>
    /// <param name="names">The name table of the language.</param>
    /// <returns>The era name.</returns>
    internal virtual string Era(long year, DateNames names) => names.Eras[year < 0 ? 0 : 1];

    /// <summary>Divides and rounds toward negative infinity.</summary>
    /// <param name="value">The dividend.</param>
    /// <param name="divisor">The positive divisor.</param>
    /// <returns>The floor of the quotient.</returns>
    protected static long FloorDivide(long value, long divisor)
    {
        var quotient = value / divisor;
        return value % divisor < 0 ? quotient - 1 : quotient;
    }
}
