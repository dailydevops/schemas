namespace NetEvolve.Schemas.XPath.Formatting.Dates;

using System;

/// <summary>
/// The registry of the name tables of the date and time formatting, one file per language (<c>DateNamesEnglish</c>, <c>DateNamesGerman</c>,
/// and so on). A language tag is matched by its primary subtag without regard to case, so <c>de-AT</c> and <c>DE</c> select German; the
/// region and the other subtags do not change a name. An absent or empty tag is the default language, English.
/// </summary>
/// <remarks>
/// Limitation: the supported languages are English, German, French, Spanish, Italian, and Dutch; any other well-formed tag falls back to
/// English, and the caller prefixes <c>[Language: en]</c> as Functions and Operators 3.1, section 9.8.4.8 prescribes. A tag that is not
/// well formed (a subtag that is empty, longer than 8 characters, or not made of letters and digits, or a primary subtag with a digit)
/// is no language and falls back the same way.
/// </remarks>
internal static class DateNamesRegistry
{
    private static readonly DateNames[] Tables =
    [
        DateNamesEnglish.Table,
        DateNamesGerman.Table,
        DateNamesFrench.Table,
        DateNamesSpanish.Table,
        DateNamesItalian.Table,
        DateNamesDutch.Table,
    ];

    /// <summary>Gets the table of the default language.</summary>
    internal static DateNames Default => DateNamesEnglish.Table;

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

    /// <summary>Selects the names for a language argument.</summary>
    /// <param name="language">The language argument: a BCP 47 tag, or <see langword="null"/> or empty for the default.</param>
    /// <param name="fallback">Whether English stands in for a language that has no table.</param>
    /// <returns>The table to use.</returns>
    internal static DateNames Resolve(string? language, out bool fallback)
    {
        fallback = false;
        if (string.IsNullOrEmpty(language))
        {
            return Default;
        }

        var tag = language.AsSpan();
        if (!IsWellFormed(tag))
        {
            fallback = true;
            return Default;
        }

        var dash = tag.IndexOf('-');
        var primary = dash < 0 ? tag : tag.Slice(0, dash);
        for (var i = 0; i < Tables.Length; i++)
        {
            if (primary.Equals(Tables[i].Language.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return Tables[i];
            }
        }

        fallback = true;
        return Default;
    }

    // Subtags of 1 to 8 characters; the primary one is letters only, the others letters and digits.
    private static bool IsWellFormed(ReadOnlySpan<char> tag)
    {
        var first = true;
        var length = 0;
        foreach (var c in tag)
        {
            if (c == '-')
            {
                if (length == 0)
                {
                    return false;
                }

                first = false;
                length = 0;
                continue;
            }

            if (++length > 8 || !(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' || (!first && c is >= '0' and <= '9')))
            {
                return false;
            }
        }

        return length > 0;
    }
}
