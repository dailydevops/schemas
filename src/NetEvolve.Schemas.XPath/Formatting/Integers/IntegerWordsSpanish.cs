namespace NetEvolve.Schemas.XPath.Formatting.Integers;

using System.Numerics;
using System.Text;

/// <summary>
/// The Spanish number words (language tag <c>es</c>) in the masculine form: <c>uno</c> becomes <c>un</c> before <c>mil</c> and
/// <c>millón</c>, <c>cien</c> and <c>ciento</c>, <c>mil millones</c> for 10<sup>9</sup>; the ordinals are written as one word per
/// part (<c>centésimo vigésimo tercero</c>). The words cover 0 up to 999 999 999 999.
/// </summary>
internal sealed class IntegerWordsSpanish : IntegerWords
{
    private static readonly string[] Units =
    [
        "cero",
        "uno",
        "dos",
        "tres",
        "cuatro",
        "cinco",
        "seis",
        "siete",
        "ocho",
        "nueve",
        "diez",
        "once",
        "doce",
        "trece",
        "catorce",
        "quince",
        "dieciséis",
        "diecisiete",
        "dieciocho",
        "diecinueve",
        "veinte",
        "veintiuno",
        "veintidós",
        "veintitrés",
        "veinticuatro",
        "veinticinco",
        "veintiséis",
        "veintisiete",
        "veintiocho",
        "veintinueve",
    ];

    private static readonly string[] Tens =
    [
        "",
        "",
        "",
        "treinta",
        "cuarenta",
        "cincuenta",
        "sesenta",
        "setenta",
        "ochenta",
        "noventa",
    ];

    private static readonly string[] Hundreds =
    [
        "",
        "ciento",
        "doscientos",
        "trescientos",
        "cuatrocientos",
        "quinientos",
        "seiscientos",
        "setecientos",
        "ochocientos",
        "novecientos",
    ];

    private static readonly string[] OrdinalUnits =
    [
        "",
        "primero",
        "segundo",
        "tercero",
        "cuarto",
        "quinto",
        "sexto",
        "séptimo",
        "octavo",
        "noveno",
    ];

    private static readonly string[] OrdinalTens =
    [
        "",
        "décimo",
        "vigésimo",
        "trigésimo",
        "cuadragésimo",
        "quincuagésimo",
        "sexagésimo",
        "septuagésimo",
        "octogésimo",
        "nonagésimo",
    ];

    private static readonly string[] OrdinalHundreds =
    [
        "",
        "centésimo",
        "ducentésimo",
        "tricentésimo",
        "cuadringentésimo",
        "quingentésimo",
        "sexcentésimo",
        "septingentésimo",
        "octingentésimo",
        "noningentésimo",
    ];

    private IntegerWordsSpanish()
        : base("es", 1_000_000_000_000) { }

    /// <summary>Gets the table.</summary>
    internal static IntegerWordsSpanish Table { get; } = new();

    /// <inheritdoc />
    internal override string Cardinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 0)
        {
            return Units[0];
        }

        var builder = new StringBuilder();
        var millions = (int)(number / 1_000_000);
        if (millions > 0)
        {
            _ = builder.Append(Below1000000(millions, true)).Append(millions == 1 ? " millón" : " millones");
        }

        var rest = (int)(number % 1_000_000);
        if (rest > 0)
        {
            _ = builder.Append(builder.Length > 0 ? " " : string.Empty).Append(Below1000000(rest, false));
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    internal override string Ordinal(BigInteger value)
    {
        var number = (long)value;
        if (number == 0)
        {
            return Units[0];
        }

        var parts = new StringBuilder();
        var millions = (int)(number / 1_000_000);
        if (millions > 0)
        {
            Append(parts, millions == 1 ? "millonésimo" : $"{Unaccented(Below1000000(millions, true))}millonésimo");
        }

        var thousands = (int)(number / 1000 % 1000);
        if (thousands > 0)
        {
            Append(parts, thousands == 1 ? "milésimo" : $"{Unaccented(Below1000(thousands, true))}milésimo");
        }

        var rest = (int)(number % 1000);
        if (rest > 0)
        {
            if (rest >= 100)
            {
                Append(parts, OrdinalHundreds[rest / 100]);
            }

            var below = rest % 100;
            if (below == 11)
            {
                Append(parts, "undécimo");
            }
            else if (below == 12)
            {
                Append(parts, "duodécimo");
            }
            else
            {
                if (below >= 10)
                {
                    Append(parts, OrdinalTens[below / 10]);
                }

                if (below % 10 > 0)
                {
                    Append(parts, OrdinalUnits[below % 10]);
                }
            }
        }

        return parts.ToString();
    }

    /// <inheritdoc />
    internal override string DecimalOrdinal(BigInteger value) => ".º";

    // A cardinal that is written together with the ordinal ending loses its accent: veintidós + milésimo = veintidosmilésimo.
    private static string Unaccented(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                'á' => 'a',
                'é' => 'e',
                'í' => 'i',
                'ó' => 'o',
                'ú' => 'u',
                _ => chars[i],
            };
        }

        return new string(chars);
    }

    private static void Append(StringBuilder builder, string word) =>
        _ = builder.Append(builder.Length > 0 ? " " : string.Empty).Append(word);

    // 1 to 999 999; "apocope" writes the last "uno" as "un" (before "millón" or "mil").
    private static string Below1000000(int value, bool apocope)
    {
        var thousands = value / 1000;
        var rest = value % 1000;
        var builder = new StringBuilder();
        if (thousands > 0)
        {
            _ = thousands == 1 ? builder.Append("mil") : builder.Append(Below1000(thousands, true)).Append(" mil");
        }

        if (rest > 0)
        {
            _ = builder.Append(builder.Length > 0 ? " " : string.Empty).Append(Below1000(rest, apocope));
        }

        return builder.ToString();
    }

    private static string Below1000(int value, bool apocope)
    {
        if (value == 100)
        {
            return "cien";
        }

        var hundreds = value / 100;
        var rest = value % 100;
        var builder = new StringBuilder();
        if (hundreds > 0)
        {
            _ = builder.Append(Hundreds[hundreds]);
        }

        if (rest == 0)
        {
            return builder.ToString();
        }

        _ = builder.Append(hundreds > 0 ? " " : string.Empty);
        string text;
        if (rest < 30)
        {
            text = Units[rest];
            if (apocope && rest is 1 or 21)
            {
                text = rest == 1 ? "un" : "veintiún";
            }
        }
        else
        {
            var unit = rest % 10;
            text = unit == 0 ? Tens[rest / 10] : $"{Tens[rest / 10]} y {(unit == 1 && apocope ? "un" : Units[unit])}";
        }

        return builder.Append(text).ToString();
    }
}
