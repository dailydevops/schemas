namespace NetEvolve.Schemas.XPath.Formatting.Dates;

/// <summary>
/// The upper and the lower case of the date names. The letters of the name tables are ASCII and the Latin-1 letters (<c>U+00C0</c> to
/// <c>U+00FE</c>), which a fixed offset maps, so the result never depends on the culture or on the casing data of the runtime.
/// </summary>
internal static class DateCasing
{
    private const int Offset = 'a' - 'A';

    /// <summary>Gets the name in upper case.</summary>
    /// <param name="text">The name.</param>
    /// <returns>The upper case.</returns>
    internal static string Upper(string text) => Map(text, upper: true);

    /// <summary>Gets the name in lower case.</summary>
    /// <param name="text">The name.</param>
    /// <returns>The lower case.</returns>
    internal static string Lower(string text) => Map(text, upper: false);

    private static string Map(string text, bool upper)
    {
        var chars = text.ToCharArray();
        var changed = false;
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (upper ? IsLower(c) : IsUpper(c))
            {
                chars[i] = (char)(upper ? c - Offset : c + Offset);
                changed = true;
            }
        }

        return changed ? new string(chars) : text;
    }

    // The sharp s (U+00DF) and the division sign (U+00F7) have no partner at the fixed offset.
    private static bool IsLower(char c) => c is >= 'a' and <= 'z' || (c is >= 'à' and <= 'þ' && c != '÷');

    private static bool IsUpper(char c) => c is >= 'A' and <= 'Z' || (c is >= 'À' and <= 'Þ' && c != '×');
}
