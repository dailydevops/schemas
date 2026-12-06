namespace NetEvolve.Schemas.Xml.Datatypes.PrecisionDecimal;

using System;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;

/// <summary>
/// The value space of <c>xs:precisionDecimal</c> (W3C note "An XSD datatype for IEEE floating-point decimal"): a finite number with a
/// scale that keeps its trailing zeros, negative zero, positive and negative infinity, and NaN.
/// </summary>
/// <remarks>
/// <para>
/// A finite value is <c>coefficient x 10^-scale</c>, where the coefficient holds every digit of the lexical form (so <c>1.0</c> and
/// <c>1.00</c> have scales one and two and are equal but not identical). <see cref="Equals(XsdPrecisionDecimal)"/> is identity: same
/// number, scale, and sign; use <see cref="Compare"/> for the order of the value space, which is partial (NaN is incomparable with every
/// value, itself included, and <c>-0</c> equals <c>0</c>).
/// </para>
/// <para>Limitation: parsing caps the digit count (<see cref="DefaultMaxDigits"/>) and requires the scale to fit a 32-bit integer.</para>
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly struct XsdPrecisionDecimal : IEquatable<XsdPrecisionDecimal>
{
    /// <summary>The default maximum number of digits of the coefficient of a lexical form.</summary>
    public const int DefaultMaxDigits = 4096;

    private readonly BigInteger _coefficient;
    private readonly bool _negative;

    private XsdPrecisionDecimal(XsdPrecisionDecimalKind kind, BigInteger coefficient, int scale, bool negative)
    {
        Kind = kind;
        _coefficient = coefficient;
        Scale = scale;
        _negative = negative;
    }

    /// <summary>Gets the shape of the value.</summary>
    public XsdPrecisionDecimalKind Kind { get; }

    /// <summary>Gets the scale of a finite value (negative for a multiple of a power of ten), zero otherwise.</summary>
    public int Scale { get; }

    /// <summary>Gets a value indicating whether the sign is negative; true for negative numbers, negative zero, and negative infinity.</summary>
    public bool IsNegative =>
        Kind == XsdPrecisionDecimalKind.NegativeInfinity || (Kind == XsdPrecisionDecimalKind.Finite && _negative);

    /// <summary>Gets the signed coefficient of a finite value, zero otherwise.</summary>
    public BigInteger Coefficient => _negative ? -_coefficient : _coefficient;

    /// <summary>Gets the number of digits of the coefficient of a finite value (one for zero), zero for the special values; the quantity of the <c>totalDigits</c> facet.</summary>
    public int Precision =>
        Kind != XsdPrecisionDecimalKind.Finite ? 0
        : _coefficient.IsZero ? 1
        : _coefficient.ToString(CultureInfo.InvariantCulture).Length;

    /// <summary>Gets a value indicating whether the value is finite and zero.</summary>
    public bool IsZero => Kind == XsdPrecisionDecimalKind.Finite && _coefficient.IsZero;

    /// <summary>Gets positive infinity.</summary>
    public static XsdPrecisionDecimal PositiveInfinity =>
        new(XsdPrecisionDecimalKind.PositiveInfinity, default, 0, false);

    /// <summary>Gets negative infinity.</summary>
    public static XsdPrecisionDecimal NegativeInfinity =>
        new(XsdPrecisionDecimalKind.NegativeInfinity, default, 0, true);

    /// <summary>Gets NaN.</summary>
    public static XsdPrecisionDecimal NaN => new(XsdPrecisionDecimalKind.NaN, default, 0, false);

    /// <summary>Creates a finite value.</summary>
    /// <param name="coefficient">The signed coefficient.</param>
    /// <param name="scale">The scale.</param>
    /// <param name="negativeZero">Whether a zero coefficient is negative zero; ignored for a non-zero coefficient.</param>
    /// <returns>The value <paramref name="coefficient"/> x 10^-<paramref name="scale"/>.</returns>
    public static XsdPrecisionDecimal Create(BigInteger coefficient, int scale, bool negativeZero = false) =>
        new(
            XsdPrecisionDecimalKind.Finite,
            BigInteger.Abs(coefficient),
            scale,
            coefficient.IsZero ? negativeZero : coefficient.Sign < 0
        );

    /// <summary>Parses the lexical space of <c>xs:precisionDecimal</c>: a decimal numeral with an optional exponent, <c>INF</c>, <c>+INF</c>, <c>-INF</c>, or <c>NaN</c>; no whitespace.</summary>
    /// <param name="lexical">The lexical form.</param>
    /// <param name="maxDigits">The maximum number of digits of the coefficient, leading zeros included.</param>
    /// <returns>The value, or the error with its offset.</returns>
    public static ParseResult<XsdPrecisionDecimal> Parse(ReadOnlySpan<char> lexical, int maxDigits = DefaultMaxDigits)
    {
        if (lexical.SequenceEqual("NaN".AsSpan()))
        {
            return new(NaN);
        }

        var negative = lexical.Length > 0 && lexical[0] == '-';
        var i = lexical.Length > 0 && lexical[0] is '+' or '-' ? 1 : 0;
        if (lexical.Slice(i).SequenceEqual("INF".AsSpan()))
        {
            return new(negative ? NegativeInfinity : PositiveInfinity);
        }

        var digits = new StringBuilder();
        var fraction = 0;
        var seenPoint = false;
        for (; i < lexical.Length; i++)
        {
            var c = lexical[i];
            if (c == '.' && !seenPoint)
            {
                seenPoint = true;
            }
            else if (c is >= '0' and <= '9')
            {
                if (digits.Length == maxDigits)
                {
                    return new(DatatypeError.DigitCap, i);
                }

                _ = digits.Append(c);
                fraction += seenPoint ? 1 : 0;
            }
            else
            {
                break;
            }
        }

        if (digits.Length == 0)
        {
            return new(i < lexical.Length ? DatatypeError.InvalidCharacter : DatatypeError.InvalidLexicalForm, i);
        }

        long exponent = 0;
        if (i < lexical.Length)
        {
            if (lexical[i] is not ('e' or 'E'))
            {
                return new(DatatypeError.InvalidCharacter, i);
            }

            i++;
            var expNegative = i < lexical.Length && lexical[i] == '-';
            i += i < lexical.Length && lexical[i] is '+' or '-' ? 1 : 0;
            if (i == lexical.Length)
            {
                return new(DatatypeError.InvalidLexicalForm, i);
            }

            for (; i < lexical.Length; i++)
            {
                if (lexical[i] is < '0' or > '9')
                {
                    return new(DatatypeError.InvalidCharacter, i);
                }

                exponent = Math.Min((exponent * 10) + (lexical[i] - '0'), 10_000_000_000L);
            }

            exponent = expNegative ? -exponent : exponent;
        }

        var scale = fraction - exponent;
        if (scale is > int.MaxValue or < int.MinValue)
        {
            return new(DatatypeError.Overflow, lexical.Length);
        }

        var magnitude = BigInteger.Parse(digits.ToString(), CultureInfo.InvariantCulture);
        return new(Create(negative ? -magnitude : magnitude, (int)scale, negative));
    }

    /// <summary>Compares two values in the order of the value space.</summary>
    /// <param name="a">The first value.</param>
    /// <param name="b">The second value.</param>
    /// <returns>The order; <see cref="XsdOrder.Incomparable"/> when either value is NaN.</returns>
    public static XsdOrder Compare(in XsdPrecisionDecimal a, in XsdPrecisionDecimal b)
    {
        if (a.Kind == XsdPrecisionDecimalKind.NaN || b.Kind == XsdPrecisionDecimalKind.NaN)
        {
            return XsdOrder.Incomparable;
        }

        var rank = Rank(a).CompareTo(Rank(b));
        if (rank != 0 || a.Kind != XsdPrecisionDecimalKind.Finite)
        {
            return Order(rank);
        }

        var signA =
            a._coefficient.IsZero ? 0
            : a._negative ? -1
            : 1;
        var signB =
            b._coefficient.IsZero ? 0
            : b._negative ? -1
            : 1;
        if (signA != signB)
        {
            return Order(signA.CompareTo(signB));
        }

        if (signA == 0)
        {
            return XsdOrder.Equal;
        }

        // The adjusted exponents decide before any alignment, so a huge scale never allocates a huge power of ten.
        var adjustedA = (long)a.Precision - a.Scale;
        var adjustedB = (long)b.Precision - b.Scale;
        if (adjustedA != adjustedB)
        {
            return Order(signA * adjustedA.CompareTo(adjustedB));
        }

        var scale = Math.Max(a.Scale, b.Scale);
        var left = a._coefficient * BigInteger.Pow(10, scale - a.Scale);
        var right = b._coefficient * BigInteger.Pow(10, scale - b.Scale);
        return Order(signA * left.CompareTo(right));
    }

    /// <inheritdoc />
    /// <remarks>Identity: the same kind, number, scale, and sign; every NaN is the NaN of the value space.</remarks>
    public bool Equals(XsdPrecisionDecimal other) =>
        Kind == other.Kind
        && (
            Kind != XsdPrecisionDecimalKind.Finite
            || (Scale == other.Scale && _negative == other._negative && _coefficient == other._coefficient)
        );

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is XsdPrecisionDecimal other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() =>
        unchecked((((((int)Kind * 397) ^ Scale) * 397) ^ _coefficient.GetHashCode()) * 397 ^ (_negative ? 1 : 0));

    /// <summary>Gets the canonical lexical form of the note.</summary>
    /// <returns>The canonical form.</returns>
    public override string ToString()
    {
        switch (Kind)
        {
            case XsdPrecisionDecimalKind.NaN:
                return "NaN";
            case XsdPrecisionDecimalKind.PositiveInfinity:
                return "INF";
            case XsdPrecisionDecimalKind.NegativeInfinity:
                return "-INF";
        }

        var digits = _coefficient.ToString(CultureInfo.InvariantCulture);
        var text = new StringBuilder(digits.Length + 12);
        _ = text.Append(_negative ? "-" : string.Empty);
        var adjusted = (long)digits.Length - 1 - Scale;
        if (Scale >= 0 && (_coefficient.IsZero || adjusted is >= -6 and <= 5))
        {
            // Decimal form: pad with leading zeros so that at least one digit precedes the point.
            _ = text.Append(digits);
            _ = text.Insert(_negative ? 1 : 0, "0", Math.Max(0, Scale + 1 - digits.Length));
            if (Scale > 0)
            {
                _ = text.Insert(text.Length - Scale, '.');
            }

            return text.ToString();
        }

        _ = text.Append(digits);
        if (digits.Length > 1)
        {
            _ = text.Insert(_negative ? 2 : 1, '.');
        }

        return text.Append('E').Append(adjusted.ToString(CultureInfo.InvariantCulture)).ToString();
    }

    /// <summary>Determines whether two values are identical.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when identical.</returns>
    public static bool operator ==(XsdPrecisionDecimal left, XsdPrecisionDecimal right) => left.Equals(right);

    /// <summary>Determines whether two values are not identical.</summary>
    /// <param name="left">The first value.</param>
    /// <param name="right">The second value.</param>
    /// <returns><see langword="true"/> when not identical.</returns>
    public static bool operator !=(XsdPrecisionDecimal left, XsdPrecisionDecimal right) => !left.Equals(right);

    private static int Rank(in XsdPrecisionDecimal value) =>
        value.Kind switch
        {
            XsdPrecisionDecimalKind.NegativeInfinity => -1,
            XsdPrecisionDecimalKind.PositiveInfinity => 1,
            _ => 0,
        };

    private static XsdOrder Order(int comparison) =>
        comparison < 0 ? XsdOrder.Less
        : comparison > 0 ? XsdOrder.Greater
        : XsdOrder.Equal;
}
