namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The Old Style calendar (<c>OS</c>): the proleptic Julian calendar, in which every fourth year is a leap year, with the year numbering
/// of the Gregorian calendar (year 0 is 1 BC). The months and the eras are the names of the language table.
/// </summary>
internal sealed class DateCalendarJulian : DateCalendar
{
    // The days from 0000-03-01 of the Julian calendar to 1970-01-01 of the Gregorian calendar (1969-12-19 Julian).
    private const long Shift = 719470;

    /// <summary>The calendar <c>OS</c>.</summary>
    internal static readonly DateCalendarJulian Instance = new();

    private DateCalendarJulian() { }

    /// <inheritdoc />
    internal override string Designator => "OS";

    /// <inheritdoc />
    internal override int DaysInMonth(long year, int month) =>
        month switch
        {
            2 => year % 4 == 0 ? 29 : 28,
            4 or 6 or 9 or 11 => 30,
            _ => 31,
        };

    /// <inheritdoc />
    internal override long ToDays(long year, int month, int day)
    {
        year -= month <= 2 ? 1 : 0;
        var cycle = FloorDivide(year, 4);
        var yearOfCycle = year - (cycle * 4);
        var dayOfYear = ((153 * (month + (month > 2 ? -3 : 9))) + 2) / 5 + day - 1;
        return (cycle * 1461) + (yearOfCycle * 365) + dayOfYear - Shift;
    }

    /// <inheritdoc />
    internal override void FromDays(long days, out long year, out int month, out int day)
    {
        var shifted = days + Shift;
        var cycle = FloorDivide(shifted, 1461);
        var dayOfCycle = shifted - (cycle * 1461);
        var yearOfCycle = dayOfCycle / 365;
        if (yearOfCycle > 3)
        {
            yearOfCycle = 3;
        }

        var dayOfYear = dayOfCycle - (yearOfCycle * 365);
        var monthPart = ((5 * dayOfYear) + 2) / 153;
        day = (int)(dayOfYear - (((153 * monthPart) + 2) / 5) + 1);
        month = (int)(monthPart < 10 ? monthPart + 3 : monthPart - 9);
        year = (cycle * 4) + yearOfCycle + (month <= 2 ? 1 : 0);
    }
}
