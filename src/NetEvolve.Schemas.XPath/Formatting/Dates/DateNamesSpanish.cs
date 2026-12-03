namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>The Spanish names of the date and time formatting (language tag <c>es</c>).</summary>
internal static class DateNamesSpanish
{
    /// <summary>Gets the table.</summary>
    internal static DateNames Table { get; } =
        new(
            "es",
            [
                "Enero",
                "Febrero",
                "Marzo",
                "Abril",
                "Mayo",
                "Junio",
                "Julio",
                "Agosto",
                "Septiembre",
                "Octubre",
                "Noviembre",
                "Diciembre",
            ],
            ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sept", "Oct", "Nov", "Dic"],
            ["Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo"],
            ["Lun", "Mar", "Mié", "Jue", "Vie", "Sáb", "Dom"],
            ["a. m.", "p. m."],
            ["a. C.", "d. C."]
        );
}
