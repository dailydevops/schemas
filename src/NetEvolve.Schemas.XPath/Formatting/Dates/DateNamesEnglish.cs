namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The English names of the date and time formatting (language tag <c>en</c>).</summary>
internal static class DateNamesEnglish
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "en",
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
            ],
            ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
            ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"],
            ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"],
            ["Am", "Pm"],
            ["BC", "AD"]
        );
}
