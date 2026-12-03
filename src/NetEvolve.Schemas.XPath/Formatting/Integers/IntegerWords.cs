namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;

/// <summary>
/// The number words of one language for <c>fn:format-integer</c> (the sequences <c>w</c>, <c>W</c>, and <c>Ww</c>, and the ordinal
/// modifier). The rules and the tables are hand-written and embedded, so the output is the same on every target framework and does not
/// depend on the culture or the data of the operating system. A table writes lower case; the formatter derives the upper and the title
/// presentation.
/// </summary>
internal abstract class IntegerWords
{
    /// <summary>Initializes a new instance of the <see cref="IntegerWords"/> class.</summary>
    /// <param name="language">The primary language subtag in lower case.</param>
    /// <param name="limit">The first value that has no words: the words cover 0 up to this value, exclusive.</param>
    protected IntegerWords(string language, BigInteger limit)
    {
        Language = language;
        Limit = limit;
    }

    /// <summary>Gets the primary language subtag in lower case.</summary>
    internal string Language { get; }

    /// <summary>Gets the first value that has no words, which the formatter writes as decimal digits instead.</summary>
    internal BigInteger Limit { get; }

    /// <summary>Writes the cardinal words.</summary>
    /// <param name="value">The value, at least 0 and below <see cref="Limit"/>.</param>
    /// <returns>The words in lower case.</returns>
    internal abstract string Cardinal(BigInteger value);

    /// <summary>Writes the ordinal words in the default (masculine) form.</summary>
    /// <param name="value">The value, at least 0 and below <see cref="Limit"/>.</param>
    /// <returns>The words in lower case.</returns>
    internal abstract string Ordinal(BigInteger value);

    /// <summary>Gets the suffix of a decimal ordinal (<c>1;o</c>), such as <c>st</c> in English.</summary>
    /// <param name="value">The value, at least 0.</param>
    /// <returns>The suffix, which follows the digits.</returns>
    internal abstract string DecimalOrdinal(BigInteger value);

    /// <summary>Whether a text ends with a suffix, compared by ordinal characters.</summary>
    /// <param name="text">The text.</param>
    /// <param name="suffix">The suffix.</param>
    /// <returns><see langword="true"/> when the text ends with the suffix.</returns>
    protected static bool EndsWith(string text, string suffix) =>
        text.EndsWith(suffix, System.StringComparison.Ordinal);

    /// <summary>Replaces the end of a text.</summary>
    /// <param name="text">The text, which ends with <paramref name="suffix"/>.</param>
    /// <param name="suffix">The ending to cut.</param>
    /// <param name="replacement">The new ending.</param>
    /// <returns>The changed text.</returns>
    protected static string ReplaceEnd(string text, string suffix, string replacement) =>
        string.Concat(text.Substring(0, text.Length - suffix.Length), replacement);

    /// <summary>Finds where the last space-separated word of a text starts.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The index of the first character of the last word.</returns>
    protected static int LastWordStart(string text) => text.LastIndexOfAny([' ']) + 1;
}
