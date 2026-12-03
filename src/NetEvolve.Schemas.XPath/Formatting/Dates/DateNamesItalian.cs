namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The Italian names of the date and time formatting (language tag <c>it</c>).</summary>
internal static class DateNamesItalian
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "it",
            [
                "Gennaio",
                "Febbraio",
                "Marzo",
                "Aprile",
                "Maggio",
                "Giugno",
                "Luglio",
                "Agosto",
                "Settembre",
                "Ottobre",
                "Novembre",
                "Dicembre",
            ],
            ["Gen", "Feb", "Mar", "Apr", "Mag", "Giu", "Lug", "Ago", "Set", "Ott", "Nov", "Dic"],
            ["Lunedì", "Martedì", "Mercoledì", "Giovedì", "Venerdì", "Sabato", "Domenica"],
            ["Lun", "Mar", "Mer", "Gio", "Ven", "Sab", "Dom"],
            ["AM", "PM"],
            ["a.C.", "d.C."]
        );
}
