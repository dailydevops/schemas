namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The Buddhist Era (<c>BE</c>): the Gregorian calendar with the year numbered from the death of the Buddha, so the year is the
/// Gregorian year plus 543. The year starts on 1 January in every year (the former Thai custom of a year that starts on 1 April is not
/// modeled). The era name is <c>BE</c>, and <c>BBE</c> for the years before it (year 0 and below).
/// </summary>
internal sealed class DateCalendarBuddhist : DateCalendar
{
    private const long Offset = 543;

    /// <summary>The calendar <c>BE</c>.</summary>
    internal static readonly DateCalendarBuddhist Instance = new();

    private DateCalendarBuddhist() { }

    /// <inheritdoc />
    internal override string Designator => "BE";

    /// <inheritdoc />
    internal override int DaysInMonth(long year, int month) =>
        DateCalendarGregorian.DaysInGregorianMonth(year - Offset, month);

    /// <inheritdoc />
    internal override long ToDays(long year, int month, int day) =>
        DateCalendarGregorian.DaysFromCivil(year - Offset, month, day);

    /// <inheritdoc />
    internal override void FromDays(long days, out long year, out int month, out int day)
    {
        DateCalendarGregorian.CivilFromDays(days, out year, out month, out day);
        year += Offset;
    }

    /// <inheritdoc />
    internal override string Era(long year, DateNames names) => year < 1 ? "BBE" : "BE";
}
