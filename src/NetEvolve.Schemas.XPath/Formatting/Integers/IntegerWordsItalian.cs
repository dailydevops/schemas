namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using System.Text;

/// <summary>
/// The Italian number words (language tag <c>it</c>) in the masculine form: the numbers below one million are one word
/// (<c>duecentotrentaquattromila</c>), the final vowel of the tens drops before <c>uno</c> and <c>otto</c> (<c>ventuno</c>,
/// <c>trentotto</c>), <c>tre</c> carries the accent at the end of a compound (<c>ventitré</c>), and <c>milione</c> and
/// <c>miliardo</c> stand apart with their plural. The words cover 0 up to 999 999 999 999.
/// </summary>
internal sealed class IntegerWordsItalian : IntegerWords
{
    private static readonly string[] Units =
    [
        "zero",
        "uno",
        "due",
        "tre",
        "quattro",
        "cinque",
        "sei",
        "sette",
        "otto",
        "nove",
        "dieci",
        "undici",
        "dodici",
        "tredici",
        "quattordici",
        "quindici",
        "sedici",
        "diciassette",
        "diciotto",
        "diciannove",
    ];

    private static readonly string[] Tens =
    [
        "",
        "",
        "venti",
        "trenta",
        "quaranta",
        "cinquanta",
        "sessanta",
        "settanta",
        "ottanta",
        "novanta",
    ];

    private static readonly string[] OrdinalUnits =
    [
        "zeresimo",
        "primo",
        "secondo",
        "terzo",
        "quarto",
        "quinto",
        "sesto",
        "settimo",
        "ottavo",
        "nono",
        "decimo",
    ];

    private IntegerWordsItalian()
        : base("it", 1_000_000_000_000) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsItalian Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 0)
        {
            return Units[0];
        }

        var builder = new StringBuilder();
        Scale(builder, (int)(number / 1_000_000_000), "miliardo", "miliardi");
        Scale(builder, (int)(number / 1_000_000 % 1000), "milione", "milioni");
        var rest = (int)(number % 1_000_000);
        if (rest > 0)
        {
            _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
            var thousands = rest / 1000;
            if (thousands > 0)
            {
                _ = thousands == 1 ? builder.Append("mille") : builder.Append(Below1000(thousands)).Append("mila");
            }

            if (rest % 1000 > 0)
            {
                _ = builder.Append(Below1000(rest % 1000));
            }
        }

        // A compound that ends with "tre" carries the accent: ventitré, centotré (but "tre" alone and "ventitremila" do not).
        var text = builder.ToString();
        var cut = LastWordStart(text);
        return EndsWith(text, "tre") && text.Length - cut > 3 ? ReplaceEnd(text, "tre", "tré") : text;
    }

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        if (value <= 10)
        {
            return OrdinalUnits[(int)value];
        }

        var text = Cardinal(value);
        foreach (var noun in new[] { "milione", "milioni", "miliardo", "miliardi" })
        {
            if (EndsWith(text, $" {noun}"))
            {
                var head = text.Substring(0, text.Length - noun.Length - 1);
                var cut = LastWordStart(head);
                var count = head.Substring(cut);
                var stem = noun.Substring(0, noun.Length - 1);
                return string.Concat(head.Substring(0, cut), count == "un" ? string.Empty : count, stem, "esimo");
            }
        }

        if (EndsWith(text, "mila"))
        {
            return ReplaceEnd(text, "mila", "millesimo");
        }

        if (EndsWith(text, "tré"))
        {
            return ReplaceEnd(text, "tré", "treesimo");
        }

        if (EndsWith(text, "tre") || EndsWith(text, "sei"))
        {
            return string.Concat(text, "esimo");
        }

        return string.Concat(text.Substring(0, text.Length - 1), "esimo");
    }

    /// <inheritdoc />
    protected override string Vary(string ordinal, string variation) =>
        ReplaceLast(
            ordinal,
            variation switch
            {
                "%spellout-ordinal-masculine" => "-o",
                "%spellout-ordinal-feminine" => "-a",
                _ => variation,
            },
            'o'
        );

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value) => "º";

    private static void Scale(StringBuilder builder, int count, string singular, string plural)
    {
        if (count == 0)
        {
            return;
        }

        _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
        _ =
            count == 1
                ? builder.Append("un ").Append(singular)
                : builder.Append(Below1000(count)).Append(' ').Append(plural);
    }

    // 1 to 999 as one word.
    private static string Below1000(int value)
    {
        var hundreds = value / 100;
        var rest = value % 100;
        var builder = new StringBuilder();
        if (hundreds > 0)
        {
            _ = builder.Append(hundreds == 1 ? string.Empty : Units[hundreds]).Append("cento");
        }

        if (rest == 0)
        {
            return builder.ToString();
        }

        if (rest < 20)
        {
            return builder.Append(Units[rest]).ToString();
        }

        var ten = Tens[rest / 10];
        var unit = rest % 10;
        if (hundreds > 0 && rest / 10 == 8)
        {
            // Cento + ottanta: the "o" of cento is dropped.
            _ = builder.Remove(builder.Length - 1, 1);
        }

        if (unit == 1 || unit == 8)
        {
            ten = ten.Substring(0, ten.Length - 1);
        }

        _ = builder.Append(ten);
        if (unit > 0)
        {
            _ = builder.Append(Units[unit]);
        }

        return builder.ToString();
    }
}
