namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using System.Text;

/// <summary>
/// The French number words (language tag <c>fr</c>) of France: <c>soixante-dix</c> and <c>quatre-vingts</c>, <c>et</c> before 1 and 11
/// in the tens (<c>vingt et un</c>), hyphens inside the numbers below 100, spaces between the other parts (the traditional
/// orthography, not the 1990 reform), and <c>cents</c>, <c>vingts</c>, and the scale words in the plural only when nothing follows
/// them. The words cover 0 up to 999 999 999 999.
/// </summary>
internal sealed class IntegerWordsFrench : IntegerWords
{
    private static readonly string[] Units =
    [
        "zéro",
        "un",
        "deux",
        "trois",
        "quatre",
        "cinq",
        "six",
        "sept",
        "huit",
        "neuf",
        "dix",
        "onze",
        "douze",
        "treize",
        "quatorze",
        "quinze",
        "seize",
    ];

    private static readonly string[] Tens = ["", "", "vingt", "trente", "quarante", "cinquante", "soixante"];

    private IntegerWordsFrench()
        : base("fr", 1_000_000_000_000) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsFrench Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value) => Write((long)value, false);

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 1)
        {
            return "premier";
        }

        var text = Write(number, true);
        if (EndsWith(text, "cinq"))
        {
            return string.Concat(text, "uième");
        }

        if (EndsWith(text, "neuf"))
        {
            return ReplaceEnd(text, "neuf", "neuvième");
        }

        if (EndsWith(text, "e"))
        {
            return ReplaceEnd(text, "e", "ième");
        }

        return string.Concat(text, "ième");
    }

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value) => value.IsOne ? "er" : "e";

    // The words of the number; for an ordinal the last part takes no plural "s" (the ending "ième" follows it).
    private static string Write(long number, bool ordinal)
    {
        if (number == 0)
        {
            return Units[0];
        }

        var parts = new[]
        {
            ((int)(number / 1_000_000_000), "milliard"),
            ((int)(number / 1_000_000 % 1000), "million"),
            ((int)(number / 1000 % 1000), "mille"),
            ((int)(number % 1000), string.Empty),
        };
        var last = parts.Length - 1;
        while (parts[last].Item1 == 0)
        {
            last--;
        }

        var builder = new StringBuilder();
        for (var i = 0; i < parts.Length; i++)
        {
            var (count, scale) = parts[i];
            if (count == 0)
            {
                continue;
            }

            _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
            var plural = !(ordinal && i == last);
            switch (scale)
            {
                case "mille":
                    _ = count == 1 ? builder.Append("mille") : builder.Append(Below1000(count, false)).Append(" mille");
                    break;
                case "":
                    _ = builder.Append(Below1000(count, plural));
                    break;
                default:
                    _ = builder.Append(Below1000(count, plural)).Append(' ').Append(scale);
                    if (count > 1 && plural)
                    {
                        _ = builder.Append('s');
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    // 1 to 999; "plural" lets "cent" and "quatre-vingt" take the "s" when the number ends with them.
    private static string Below1000(int value, bool plural)
    {
        var builder = new StringBuilder();
        var hundreds = value / 100;
        var rest = value % 100;
        if (hundreds > 0)
        {
            _ = hundreds == 1 ? builder.Append("cent") : builder.Append(Units[hundreds]).Append(" cent");
            if (hundreds > 1 && rest == 0 && plural)
            {
                _ = builder.Append('s');
            }
        }

        if (rest > 0)
        {
            _ = builder.Append(hundreds > 0 ? " " : string.Empty).Append(Below100(rest, plural));
        }

        return builder.ToString();
    }

    private static string Below100(int value, bool plural)
    {
        if (value <= 16)
        {
            return Units[value];
        }

        if (value < 20)
        {
            return $"dix-{Units[value - 10]}";
        }

        var ten = value / 10;
        var unit = value % 10;
        if (ten == 8)
        {
            // The tens after 60 count in twenties: quatre-vingts, quatre-vingt-un.
            return unit == 0 ? (plural ? "quatre-vingts" : "quatre-vingt") : $"quatre-vingt-{Units[unit]}";
        }

        if (ten == 9)
        {
            return $"quatre-vingt-{Below100(10 + unit, false)}";
        }

        if (ten == 7)
        {
            return unit == 1 ? "soixante et onze" : $"soixante-{Below100(10 + unit, false)}";
        }

        if (unit == 0)
        {
            return Tens[ten];
        }

        return unit == 1 ? $"{Tens[ten]} et un" : $"{Tens[ten]}-{Units[unit]}";
    }
}
