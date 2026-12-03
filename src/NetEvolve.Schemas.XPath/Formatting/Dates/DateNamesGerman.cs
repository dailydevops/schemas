namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The German names of the date and time formatting (language tag <c>de</c>).</summary>
internal static class DateNamesGerman
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "de",
            [
                "Januar",
                "Februar",
                "März",
                "April",
                "Mai",
                "Juni",
                "Juli",
                "August",
                "September",
                "Oktober",
                "November",
                "Dezember",
            ],
            ["Jan", "Feb", "Mär", "Apr", "Mai", "Jun", "Jul", "Aug", "Sep", "Okt", "Nov", "Dez"],
            ["Montag", "Dienstag", "Mittwoch", "Donnerstag", "Freitag", "Samstag", "Sonntag"],
            ["Mo", "Di", "Mi", "Do", "Fr", "Sa", "So"],
            ["AM", "PM"],
            ["v. Chr.", "n. Chr."]
        );
}
