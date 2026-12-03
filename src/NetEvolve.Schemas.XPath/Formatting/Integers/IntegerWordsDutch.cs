namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using System.Text;

/// <summary>
/// The Dutch number words (language tag <c>nl</c>): the numbers below one million are one word (<c>honderddrieëntwintig</c>), the unit
/// comes before the tens with <c>en</c> (<c>eenentwintig</c>, <c>tweeëntwintig</c>), and <c>miljoen</c> and <c>miljard</c> stand
/// apart and do not take a plural. The words cover 0 up to 999 999 999 999.
/// </summary>
internal sealed class IntegerWordsDutch : IntegerWords
{
    private static readonly string[] Units =
    [
        "nul",
        "een",
        "twee",
        "drie",
        "vier",
        "vijf",
        "zes",
        "zeven",
        "acht",
        "negen",
        "tien",
        "elf",
        "twaalf",
        "dertien",
        "veertien",
        "vijftien",
        "zestien",
        "zeventien",
        "achttien",
        "negentien",
    ];

    private static readonly string[] Tens =
    [
        "",
        "",
        "twintig",
        "dertig",
        "veertig",
        "vijftig",
        "zestig",
        "zeventig",
        "tachtig",
        "negentig",
    ];

    private IntegerWordsDutch()
        : base("nl", 1_000_000_000_000) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsDutch Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 0)
        {
            return Units[0];
        }

        var builder = new StringBuilder();
        Scale(builder, (int)(number / 1_000_000_000), "miljard");
        Scale(builder, (int)(number / 1_000_000 % 1000), "miljoen");
        var rest = (int)(number % 1_000_000);
        if (rest > 0)
        {
            _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
            var thousands = rest / 1000;
            if (thousands > 0)
            {
                _ = thousands == 1 ? builder.Append("duizend") : builder.Append(Below1000(thousands)).Append("duizend");
            }

            if (rest % 1000 > 0)
            {
                _ = builder.Append(Below1000(rest % 1000));
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        var text = Cardinal(value);
        if (EndsWith(text, "een"))
        {
            return ReplaceEnd(text, "een", "eerste");
        }

        if (EndsWith(text, "drie"))
        {
            return ReplaceEnd(text, "drie", "derde");
        }

        foreach (var ending in new[] { "ig", "acht", "honderd", "duizend", "miljoen", "miljard" })
        {
            if (EndsWith(text, ending))
            {
                return string.Concat(text, "ste");
            }
        }

        return string.Concat(text, "de");
    }

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value) => "e";

    private static void Scale(StringBuilder builder, int count, string scale)
    {
        if (count == 0)
        {
            return;
        }

        _ = builder.Append(builder.Length > 0 ? " " : string.Empty);
        _ = builder.Append(count == 1 ? "een" : Below1000(count)).Append(' ').Append(scale);
    }

    // 1 to 999 as one word; the last "een" stays "een" ("honderdeen").
    private static string Below1000(int value)
    {
        var hundreds = value / 100;
        var rest = value % 100;
        var builder = new StringBuilder();
        if (hundreds > 0)
        {
            _ = builder.Append(hundreds == 1 ? string.Empty : Units[hundreds]).Append("honderd");
        }

        if (rest == 0)
        {
            return builder.ToString();
        }

        if (rest < 20)
        {
            return builder.Append(Units[rest]).ToString();
        }

        var unit = rest % 10;
        if (unit > 0)
        {
            // The diaeresis keeps "twee" and "drie" apart from the "en": tweeëntwintig.
            _ = builder.Append(unit is 2 or 3 ? $"{Units[unit]}ën" : $"{Units[unit]}en");
        }

        return builder.Append(Tens[rest / 10]).ToString();
    }
}
