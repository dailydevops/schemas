namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The names that one language contributes to the date and time formatting: the months and the days (Monday first) with their
/// conventional abbreviations, the two day periods, and the two eras. The tables are hand-written and embedded, so the output is the
/// same on every target framework and does not depend on the culture or the data of the operating system. A name is stored in the form
/// of the title presentation (<c>Nn</c>); the upper and the lower presentation are derived by <see cref="DateCasing"/>.
/// </summary>
internal sealed class DateNames
{
    /// <summary>Initializes a new instance of the <see cref="DateNames"/> class.</summary>
    /// <param name="language">The primary language subtag in lower case.</param>
    /// <param name="months">The 12 month names, January first.</param>
    /// <param name="monthAbbreviations">The 12 abbreviations of the months.</param>
    /// <param name="days">The 7 day names, Monday first.</param>
    /// <param name="dayAbbreviations">The 7 abbreviations of the days.</param>
    /// <param name="dayPeriods">The marker before noon and the marker after noon.</param>
    /// <param name="eras">The name of the era before the common era and of the common era (<c>BC</c> and <c>AD</c> in English).</param>
    internal DateNames(
        string language,
        string[] months,
        string[] monthAbbreviations,
        string[] days,
        string[] dayAbbreviations,
        string[] dayPeriods,
        string[] eras
    )
    {
        Language = language;
        Months = months;
        MonthAbbreviations = monthAbbreviations;
        Days = days;
        DayAbbreviations = dayAbbreviations;
        DayPeriods = dayPeriods;
        Eras = eras;
    }

    /// <summary>Gets the primary language subtag in lower case.</summary>
    internal string Language { get; }

    /// <summary>Gets the month names, January first.</summary>
    internal string[] Months { get; }

    /// <summary>Gets the abbreviations of the months that a maximum width selects.</summary>
    internal string[] MonthAbbreviations { get; }

    /// <summary>Gets the day names, Monday first.</summary>
    internal string[] Days { get; }

    /// <summary>Gets the abbreviations of the days that a maximum width selects.</summary>
    internal string[] DayAbbreviations { get; }

    /// <summary>Gets the day period markers: before noon, then after noon.</summary>
    internal string[] DayPeriods { get; }

    /// <summary>Gets the era names: before the common era, then the common era.</summary>
    internal string[] Eras { get; }
}
