namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// Anno Hegirae (<c>AH</c>): the tabular civil Islamic calendar, 12 months that alternate between 30 and 29 days, with a 30-year cycle in
/// which the years 2, 5, 7, 10, 13, 16, 18, 21, 24, 26, and 29 are leap years (the last month then has 30 days). Year 1 starts on Friday,
/// 16 July 622 of the Julian calendar. The calendar is arithmetic: it does not follow the observation of the moon, so a date can differ
/// by a day from the one of the Umm al-Qura calendar or of a national calendar. The month names are transliterated English names in every
/// language, and the era names are <c>AH</c> and <c>BH</c> (before the Hijra, year 0 and below).
/// </summary>
internal sealed class DateCalendarIslamic : DateCalendar
{
    // Fixed day numbers count from 0001-01-01 of the Gregorian calendar as 1; 1970-01-01 is 719163, and 1 Muharram 1 AH is 227015.
    private const long Epoch = 227015;
    private const long UnixOffset = 719163;

    private static readonly string[] MonthNames =
    [
        "Muharram",
        "Safar",
        "Rabi' al-awwal",
        "Rabi' al-thani",
        "Jumada al-awwal",
        "Jumada al-thani",
        "Rajab",
        "Sha'ban",
        "Ramadan",
        "Shawwal",
        "Dhu al-Qi'dah",
        "Dhu al-Hijjah",
    ];

    /// <summary>The calendar <c>AH</c>.</summary>
    internal static readonly DateCalendarIslamic Instance = new();

    private DateCalendarIslamic() { }

    /// <inheritdoc />
    internal override string Designator => "AH";

    /// <inheritdoc />
    internal override int DaysInMonth(long year, int month) =>
        month % 2 == 1 || (month == 12 && IsLeap(year)) ? 30 : 29;

    /// <inheritdoc />
    internal override long ToDays(long year, int month, int day) => ToFixed(year, month, day) - UnixOffset;

    /// <inheritdoc />
    internal override void FromDays(long days, out long year, out int month, out int day)
    {
        var fixedDay = days + UnixOffset;
        year = FloorDivide((30 * (fixedDay - Epoch)) + 10646, 10631);
        var priorDays = fixedDay - ToFixed(year, 1, 1);
        month = (int)FloorDivide((11 * priorDays) + 330, 325);
        day = (int)(fixedDay - ToFixed(year, month, 1) + 1);
    }

    /// <inheritdoc />
    internal override string[] Months(DateNames names) => MonthNames;

    /// <inheritdoc />
    internal override string[]? MonthAbbreviations(DateNames names) => null;

    /// <inheritdoc />
    internal override string Era(long year, DateNames names) => year < 1 ? "BH" : "AH";

    private static bool IsLeap(long year) => ((((14 + (11 * year)) % 30) + 30) % 30) < 11;

    private static long ToFixed(long year, int month, int day) =>
        day + (29 * (month - 1)) + (month / 2) + (354 * (year - 1)) + FloorDivide(3 + (11 * year), 30) + Epoch - 1;
}
