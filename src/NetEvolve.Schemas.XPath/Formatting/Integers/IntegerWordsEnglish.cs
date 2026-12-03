namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Collections.Generic;
using System.Numerics;
using System.Text;

/// <summary>The English number words (language tag <c>en</c>), short scale up to the decillions.</summary>
internal sealed class IntegerWordsEnglish : IntegerWords
{
    private static readonly string[] Ones =
    [
        "zero",
        "one",
        "two",
        "three",
        "four",
        "five",
        "six",
        "seven",
        "eight",
        "nine",
        "ten",
        "eleven",
        "twelve",
        "thirteen",
        "fourteen",
        "fifteen",
        "sixteen",
        "seventeen",
        "eighteen",
        "nineteen",
    ];

    private static readonly string[] Tens =
    [
        "",
        "",
        "twenty",
        "thirty",
        "forty",
        "fifty",
        "sixty",
        "seventy",
        "eighty",
        "ninety",
    ];

    private static readonly string[] Scales =
    [
        "",
        "thousand",
        "million",
        "billion",
        "trillion",
        "quadrillion",
        "quintillion",
        "sextillion",
        "septillion",
        "octillion",
        "nonillion",
        "decillion",
    ];

    private IntegerWordsEnglish()
        : base("en", BigInteger.Pow(1000, Scales.Length)) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsEnglish Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value)
    {
        if (value.IsZero)
        {
            return Ones[0];
        }

        var groups = new List<int>();
        while (!value.IsZero)
        {
            value = BigInteger.DivRem(value, 1000, out var group);
            groups.Add((int)group);
        }

        var builder = new StringBuilder();
        for (var i = groups.Count - 1; i >= 0; i--)
        {
            var group = groups[i];
            if (group == 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                _ = builder.Append(i == 0 && group < 100 ? " and " : " ");
            }

            var hundreds = group / 100;
            var rest = group % 100;
            if (hundreds > 0)
            {
                _ = builder.Append(Ones[hundreds]).Append(" hundred");
            }

            if (rest > 0)
            {
                _ = builder.Append(hundreds > 0 ? " and " : string.Empty);
                _ = builder.Append(
                    rest < 20 ? Ones[rest] : Tens[rest / 10] + (rest % 10 > 0 ? $"-{Ones[rest % 10]}" : string.Empty)
                );
            }

            if (i > 0)
            {
                _ = builder.Append(' ').Append(Scales[i]);
            }
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        var text = Cardinal(value);
        var cut = text.LastIndexOfAny([' ', '-']) + 1;
        var word = text.Substring(cut);
        var ordinal = word switch
        {
            "one" => "first",
            "two" => "second",
            "three" => "third",
            "five" => "fifth",
            "eight" => "eighth",
            "nine" => "ninth",
            "twelve" => "twelfth",
            _ => word[word.Length - 1] == 'y' ? $"{word.Substring(0, word.Length - 1)}ieth" : $"{word}th",
        };
        return string.Concat(text.Substring(0, cut), ordinal);
    }

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value)
    {
        var lastTwo = (int)(value % 100);
        if (lastTwo is >= 11 and <= 13)
        {
            return "th";
        }

        return (lastTwo % 10) switch
        {
            1 => "st",
            2 => "nd",
            3 => "rd",
            _ => "th",
        };
    }
}
