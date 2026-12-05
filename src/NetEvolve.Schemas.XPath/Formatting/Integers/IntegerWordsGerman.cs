namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using System.Text;

/// <summary>
/// The German number words (language tag <c>de</c>): the numbers below one million are one word (<c>einhundertdreiundzwanzig</c>), the
/// scale words (long scale: <c>million</c>, <c>milliarde</c>) stand apart and take the plural, and the words cover 0 up to
/// 999 999 999 999.
/// </summary>
internal sealed class IntegerWordsGerman : IntegerWords
{
    private static readonly string[] Units =
    [
        "null",
        "eins",
        "zwei",
        "drei",
        "vier",
        "fünf",
        "sechs",
        "sieben",
        "acht",
        "neun",
        "zehn",
        "elf",
        "zwölf",
        "dreizehn",
        "vierzehn",
        "fünfzehn",
        "sechzehn",
        "siebzehn",
        "achtzehn",
        "neunzehn",
    ];

    private static readonly string[] Tens =
    [
        "",
        "",
        "zwanzig",
        "dreißig",
        "vierzig",
        "fünfzig",
        "sechzig",
        "siebzig",
        "achtzig",
        "neunzig",
    ];

    private IntegerWordsGerman()
        : base("de", 1_000_000_000_000) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsGerman Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 0)
        {
            return Units[0];
        }

        var builder = new StringBuilder();
        Scale(builder, (int)(number / 1_000_000_000), "milliarde", "milliarden");
        Scale(builder, (int)(number / 1_000_000 % 1000), "million", "millionen");
        var rest = (int)(number % 1_000_000);
        if (rest > 0)
        {
            _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
            var thousands = rest / 1000;
            if (thousands > 0)
            {
                _ = builder.Append(Below1000(thousands, "ein")).Append("tausend");
            }

            if (rest % 1000 > 0)
            {
                _ = builder.Append(Below1000(rest % 1000, "eins"));
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        var text = Cardinal(value);
        if (value.IsZero)
        {
            return "nullte";
        }

        // A scale word is a noun: "zwei millionen" becomes "zweimillionste".
        foreach (var (singular, plural) in new[] { ("million", "millionen"), ("milliarde", "milliarden") })
        {
            foreach (var noun in new[] { plural, singular })
            {
                if (EndsWith(text, $" {noun}"))
                {
                    var head = text.Substring(0, text.Length - noun.Length - 1);
                    var cut = LastWordStart(head);
                    var count = head.Substring(cut);
                    return string.Concat(head.Substring(0, cut), count == "eine" ? "ein" : count, singular, "ste");
                }
            }
        }

        if (EndsWith(text, "eins"))
        {
            return ReplaceEnd(text, "eins", "erste");
        }

        if (EndsWith(text, "drei"))
        {
            return ReplaceEnd(text, "drei", "dritte");
        }

        if (EndsWith(text, "sieben"))
        {
            return ReplaceEnd(text, "sieben", "siebte");
        }

        if (EndsWith(text, "acht"))
        {
            return string.Concat(text, "e");
        }

        // The numbers up to 19 take "te", the others "ste".
        var last = (int)(value % 100);
        return string.Concat(text, last is >= 1 and <= 19 ? "te" : "ste");
    }

    /// <inheritdoc />
    protected override string Vary(string ordinal, string variation) => ReplaceLast(ordinal, variation, 'e');

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value) => ".";

    private static void Scale(StringBuilder builder, int count, string singular, string plural)
    {
        if (count == 0)
        {
            return;
        }

        _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
        _ =
            count == 1
                ? builder.Append("eine ").Append(singular)
                : builder.Append(Below1000(count, "ein")).Append(' ').Append(plural);
    }

    // The word for 1 to 999 as one word; "one" is the form of the last 1 ("eins" at the end, "ein" before a scale word or "und").
    private static string Below1000(int value, string one)
    {
        var builder = new StringBuilder();
        var hundreds = value / 100;
        var rest = value % 100;
        if (hundreds > 0)
        {
            _ = builder.Append(hundreds == 1 ? "ein" : Units[hundreds]).Append("hundert");
        }

        if (rest == 0)
        {
            return builder.ToString();
        }

        if (rest < 20)
        {
            return builder.Append(rest == 1 ? one : Units[rest]).ToString();
        }

        var unit = rest % 10;
        if (unit > 0)
        {
            _ = builder.Append(unit == 1 ? "ein" : Units[unit]).Append("und");
        }

        return builder.Append(Tens[rest / 10]).ToString();
    }
}
