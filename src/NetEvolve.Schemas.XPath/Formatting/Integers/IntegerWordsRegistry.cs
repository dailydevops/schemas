namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System;

/// <summary>
/// The registry of the number words of <c>fn:format-integer</c>, one file per language (<c>IntegerWordsEnglish</c>,
/// <c>IntegerWordsGerman</c>, and so on). A language tag is matched by its primary subtag without regard to case, so <c>de-AT</c> and
/// <c>DE</c> select German; the region and the other subtags change nothing. An absent or empty tag is the default language, English.
/// </summary>
/// <remarks>
/// Limitation: the supported languages are English, German, French, Spanish, Italian, and Dutch; any other tag falls back to English,
/// which Functions and Operators 3.1, section 4.6.1 permits as an implementation-defined fallback language (it prescribes no marker
/// text for <c>fn:format-integer</c>). Words of the other languages cover 0 up to 999 999 999 999; a larger value is written in decimal
/// digits, which avoids the short and long scale of the large numbers.
/// </remarks>
internal static class IntegerWordsRegistry
{
    private static readonly IntegerWords[] Tables =
    [
        IntegerWordsEnglish.Table,
        IntegerWordsGerman.Table,
        IntegerWordsFrench.Table,
        IntegerWordsSpanish.Table,
        IntegerWordsItalian.Table,
        IntegerWordsDutch.Table,
    ];

    /// <summary>Gets the table of the default language.</summary>
    internal static IntegerWords Default => IntegerWordsEnglish.Table;

    /// <summary>Gets the language tags with a table, which the documentation lists.</summary>
    /// <returns>The primary subtags.</returns>
    internal static string[] Languages()
    {
        var languages = new string[Tables.Length];
        for (var i = 0; i < Tables.Length; i++)
        {
            languages[i] = Tables[i].Language;
        }

        return languages;
    }

    /// <summary>Selects the words for a language argument.</summary>
    /// <param name="language">The language argument: a BCP 47 tag, or <see langword="null"/> or empty for the default.</param>
    /// <returns>The table to use; English for a language without a table.</returns>
    internal static IntegerWords Resolve(string? language)
    {
        if (string.IsNullOrEmpty(language))
        {
            return Default;
        }

        var tag = language.AsSpan();
        var dash = tag.IndexOf('-');
        var primary = dash < 0 ? tag : tag.Slice(0, dash);
        for (var i = 0; i < Tables.Length; i++)
        {
            if (primary.Equals(Tables[i].Language.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return Tables[i];
            }
        }

        return Default;
    }
}
