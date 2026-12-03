namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The Dutch names of the date and time formatting (language tag <c>nl</c>).</summary>
internal static class DateNamesDutch
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "nl",
            [
                "Januari",
                "Februari",
                "Maart",
                "April",
                "Mei",
                "Juni",
                "Juli",
                "Augustus",
                "September",
                "Oktober",
                "November",
                "December",
            ],
            ["Jan", "Feb", "Mrt", "Apr", "Mei", "Jun", "Jul", "Aug", "Sep", "Okt", "Nov", "Dec"],
            ["Maandag", "Dinsdag", "Woensdag", "Donderdag", "Vrijdag", "Zaterdag", "Zondag"],
            ["Ma", "Di", "Wo", "Do", "Vr", "Za", "Zo"],
            ["a.m.", "p.m."],
            ["v.Chr.", "n.Chr."]
        );
}
