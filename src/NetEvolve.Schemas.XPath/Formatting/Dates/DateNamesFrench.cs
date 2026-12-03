namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The French names of the date and time formatting (language tag <c>fr</c>).</summary>
internal static class DateNamesFrench
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "fr",
            [
                "Janvier",
                "Février",
                "Mars",
                "Avril",
                "Mai",
                "Juin",
                "Juillet",
                "Août",
                "Septembre",
                "Octobre",
                "Novembre",
                "Décembre",
            ],
            ["Janv.", "Févr.", "Mars", "Avr.", "Mai", "Juin", "Juil.", "Août", "Sept.", "Oct.", "Nov.", "Déc."],
            ["Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi", "Dimanche"],
            ["Lun.", "Mar.", "Mer.", "Jeu.", "Ven.", "Sam.", "Dim."],
            ["AM", "PM"],
            ["av. J.-C.", "ap. J.-C."]
        );
}
