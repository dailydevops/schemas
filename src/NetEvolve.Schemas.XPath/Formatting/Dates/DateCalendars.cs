namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The registry of the calendars of the date and time formatting, keyed by the calendar designators of Functions and Operators 3.1,
/// section 9.8.4.3. Supported: <c>AD</c> and <c>CE</c> (Gregorian), <c>ISO</c>, <c>OS</c> (Old Style, the Julian calendar), <c>BE</c>
/// (Buddhist Era), and <c>AH</c> (Anno Hegirae, the tabular civil Islamic calendar). Every other designator of the specification names a
/// calendar this library does not implement, and the caller falls back to the Gregorian calendar with the marker <c>[Calendar: AD]</c>.
/// </summary>
internal static class DateCalendars
{
    private static readonly string[] Known = ["AD", "CE", "ISO", "OS", "BE", "AH"];

    /// <summary>Gets the designators with an implementation, which the documentation lists.</summary>
    /// <returns>The designators.</returns>
    internal static string[] Designators() => (string[])Known.Clone();

    /// <summary>Selects the calendar of a designator.</summary>
    /// <param name="designator">The designator, case-sensitive.</param>
    /// <param name="calendar">The calendar, when the designator has an implementation.</param>
    /// <returns><see langword="true"/> when the designator has an implementation.</returns>
    internal static bool TryResolve(string designator, out DateCalendar? calendar)
    {
        calendar = designator switch
        {
            "AD" or "CE" => DateCalendarGregorian.Ad,
            "ISO" => DateCalendarGregorian.Iso,
            "OS" => DateCalendarJulian.Instance,
            "BE" => DateCalendarBuddhist.Instance,
            "AH" => DateCalendarIslamic.Instance,
            _ => null,
        };
        return calendar is not null;
    }
}
