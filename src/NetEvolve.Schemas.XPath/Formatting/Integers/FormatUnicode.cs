namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using NetEvolve.Schemas.Xml.Text.Unicode;

/// <summary>
/// The Unicode properties that the format pictures read, taken from the table of the repository so that the result is the same on
/// every target, whatever Unicode version the runtime has.
/// </summary>
internal static class FormatUnicode
{
    private const int DigitsPerFamily = 10;

    /// <summary>Reads the code point at an index; a high surrogate that is followed by a low surrogate is read as the pair.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first UTF-16 code unit.</param>
    /// <returns>The code point; a lone surrogate is returned as its code unit.</returns>
    internal static int CodePointAt(string text, int index) =>
        char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1])
            ? char.ConvertToUtf32(text[index], text[index + 1])
            : text[index];

    /// <summary>Gets the general category of the code point at an index.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first UTF-16 code unit.</param>
    /// <returns>The category of the table.</returns>
    internal static UnicodeGeneralCategory CategoryAt(string text, int index) =>
        UnicodeTables.GetCategory(CodePointAt(text, index));

    /// <summary>Tests whether the code point at an index is a decimal digit (category <c>Nd</c>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first UTF-16 code unit.</param>
    /// <returns><see langword="true"/> for a decimal digit.</returns>
    internal static bool IsDecimalDigitAt(string text, int index) =>
        CategoryAt(text, index) == UnicodeGeneralCategory.Nd;

    /// <summary>Tests whether the code point at an index is a letter or a number.</summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first UTF-16 code unit.</param>
    /// <returns><see langword="true"/> for a letter, a decimal digit, a letter number, or another number.</returns>
    internal static bool IsAlphanumericAt(string text, int index) => IsAlphanumeric(CategoryAt(text, index));

    /// <summary>Gets the zero of the decimal digit family of a code point.</summary>
    /// <param name="codePoint">The code point.</param>
    /// <param name="zero">The digit zero of the family when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the code point is a decimal digit (category <c>Nd</c>).</returns>
    /// <remarks>A family is a run of ten digits that starts at its zero, so the zero is found from the start of the <c>Nd</c> run.</remarks>
    internal static bool TryGetDecimalDigitZero(int codePoint, out int zero)
    {
        zero = 0;
        if (UnicodeTables.GetCategory(codePoint) != UnicodeGeneralCategory.Nd)
        {
            return false;
        }

        var start = codePoint;
        while (start > 0 && UnicodeTables.GetCategory(start - 1) == UnicodeGeneralCategory.Nd)
        {
            start--;
        }

        zero = codePoint - ((codePoint - start) % DigitsPerFamily);
        return true;
    }

    /// <summary>Tests whether a category is a letter or a number.</summary>
    /// <param name="category">The category.</param>
    /// <returns><see langword="true"/> for the letter categories and for <c>Nd</c>, <c>Nl</c>, and <c>No</c>.</returns>
    internal static bool IsAlphanumeric(UnicodeGeneralCategory category) =>
        category
            is UnicodeGeneralCategory.Lu
                or UnicodeGeneralCategory.Ll
                or UnicodeGeneralCategory.Lt
                or UnicodeGeneralCategory.Lm
                or UnicodeGeneralCategory.Lo
                or UnicodeGeneralCategory.Nd
                or UnicodeGeneralCategory.Nl
                or UnicodeGeneralCategory.No;
}
