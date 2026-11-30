namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Collections.Generic;

/// <summary>
/// The registry of the further alphabetic numbering sequences of <c>format-integer</c>: a single-character format token names an
/// alphabet, the letters of which count in bijective base-N like the Latin <c>a</c> sequence. The tables are string literals, so they are
/// identical on all target frameworks; a further sequence is one more entry.
/// </summary>
internal static class IntegerAlphabets
{
    private const string GreekLower = "αβγδεζηθικλμνξοπρστυφχψω";
    private const string GreekUpper = "ΑΒΓΔΕΖΗΘΙΚΛΜΝΞΟΠΡΣΤΥΦΧΨΩ";
    private const string CyrillicLower = "абвгдежзийклмнопрстуфхцчшщъыьэюя";
    private const string CyrillicUpper = "АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ";
    private const string Hiragana =
        "あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん";
    private const string Katakana =
        "アイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワヲン";

    private static readonly Dictionary<string, string> Tokens = new()
    {
        [GreekLower.Substring(0, 1)] = GreekLower,
        [GreekUpper.Substring(0, 1)] = GreekUpper,
        [CyrillicLower.Substring(0, 1)] = CyrillicLower,
        [CyrillicUpper.Substring(0, 1)] = CyrillicUpper,
        [Hiragana.Substring(0, 1)] = Hiragana,
        [Katakana.Substring(0, 1)] = Katakana,
    };

    /// <summary>Finds the alphabet a format token names.</summary>
    /// <param name="token">The primary format token.</param>
    /// <returns>The letters in counting order, <see langword="null"/> when the token names none.</returns>
    public static string? Find(string token) => Tokens.TryGetValue(token, out var letters) ? letters : null;
}
