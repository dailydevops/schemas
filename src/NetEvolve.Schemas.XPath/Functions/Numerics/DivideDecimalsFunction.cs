namespace NetEvolve.Schemas.XPath.Functions.Numerics;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:divide-decimals($value as xs:decimal, $divisor as xs:decimal, $precision as xs:integer? := 0) as fn:division-record</c> (Functions and Operators 4.0,
/// qt4cg/qtspecs commit f0c99407, 2026-12-15): the quotient is the multiple of ten to the power of minus the precision that is the furthest from zero and
/// whose product with the divisor is not beyond <c>$value</c>, which is the quotient cut off toward zero, and the remainder is <c>$value</c> minus the product of the quotient and
/// the divisor, exactly. A zero divisor is FOAR0001. The function exists in XPath 4.0 only.
/// </summary>
/// <remarks>
/// The result is a map with the fields <c>quotient</c> and <c>remainder</c>, labeled with the built-in record type <c>fn:division-record</c>.
/// Limitation: the precision is adjusted to the range from -2^30 to <see cref="MaxPrecision"/> fraction digits, as the draft allows for an implementation limit. A precision
/// below the digits of the value gives a zero quotient without a power of ten of that size.
/// </remarks>
internal sealed class DivideDecimalsFunction : NumericFunction
{
    /// <summary>The largest number of fraction digits of the quotient; a larger precision is adjusted to it.</summary>
    internal const int MaxPrecision = 100_000;

    private const int MinPrecision = -(1 << 30);

    private static readonly XPathParameterType OneDecimal = new(XPathItemType.Decimal, Occurrence.ExactlyOne);
    private static readonly XPathParameterType OptionalInteger = new(XPathItemType.Integer, Occurrence.ZeroOrOne);

    private static readonly LabeledRecordType DivisionRecord = Label();

    private static readonly XdmItem QuotientKey = XdmItem.FromString("quotient");
    private static readonly XdmItem RemainderKey = XdmItem.FromString("remainder");

    /// <summary>Initializes a new instance of the <see cref="DivideDecimalsFunction"/> class.</summary>
    public DivideDecimalsFunction()
        : base("divide-decimals", 2, 3, [OneDecimal, OneDecimal, OptionalInteger]) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var value = ToDecimal(arguments[0][0]);
        var divisor = ToDecimal(arguments[1][0]);
        if (divisor.Sign == 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOAR0001);
        }

        var requested = arguments.Length > 2 && !arguments[2].IsEmpty ? arguments[2][0].GetSaturatedInteger() : 0L;
        var precision = (int)Math.Max(MinPrecision, Math.Min(MaxPrecision, requested));

        var quotient = Truncate(value, divisor, precision);
        var remainder = quotient.Sign == 0 ? value : value.Subtract(Multiply(quotient, divisor));

        invocation.Result = XdmMap
            .Empty.Put(QuotientKey, XdmSequence.Create(XdmItem.FromDecimal(quotient)))
            .Put(RemainderKey, XdmSequence.Create(XdmItem.FromDecimal(remainder)))
            .WithLabel(DivisionRecord)
            .ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static LabeledRecordType Label() =>
        BuiltInRecordTypes.TryGet(
            new XPathQName("http://www.w3.org/2005/xpath-functions", "division-record"),
            out var type
        )
            ? type
            : throw new InvalidOperationException("The built-in record type fn:division-record is not defined.");

    private static XsdDecimal ToDecimal(in XdmItem item)
    {
        if (item.TryGetDecimal(out var number))
        {
            return number;
        }

        _ = item.TryGetBigInteger(out var integer);
        return new XsdDecimal(integer, 0);
    }

    private static XsdDecimal Multiply(XsdDecimal left, XsdDecimal right) =>
        new(left.Mantissa * right.Mantissa, checked(left.Scale + right.Scale));

    // The quotient of value and divisor cut off toward zero at a number of fraction digits: value / divisor = (mv / md) x 10^(sd - sv), and the
    // integer part of (mv x 10^(sd - sv + precision)) / md is the quotient in units of 10^-precision. BigInteger division cuts toward zero.
    private static XsdDecimal Truncate(XsdDecimal value, XsdDecimal divisor, int precision)
    {
        if (value.Sign == 0)
        {
            return XsdDecimal.Zero;
        }

        var exponent = (long)divisor.Scale - value.Scale + precision;
        var numerator = value.Mantissa;
        var denominator = divisor.Mantissa;
        if (exponent >= 0)
        {
            numerator *= BigInteger.Pow(10, checked((int)exponent));
        }
        else if (-exponent > value.MantissaDigits())
        {
            // The numerator is below the power of ten that the denominator would be scaled by, so the integer part is zero.
            return XsdDecimal.Zero;
        }
        else
        {
            denominator *= BigInteger.Pow(10, (int)-exponent);
        }

        var quotient = BigInteger.Divide(numerator, denominator);
        var scale = precision;
        StripTrailingZeros(ref quotient, ref scale);
        return new XsdDecimal(quotient, scale);
    }

    // The constructor of XsdDecimal strips one zero at a time, which is quadratic for a quotient of 100,000 digits such as 2 x 10^100000; chunks of
    // powers of ten, largest first, take the zeros off in a logarithmic number of divisions.
    private static void StripTrailingZeros(ref BigInteger quotient, ref int scale)
    {
        if (quotient.IsZero)
        {
            scale = 0;
            return;
        }

        // The largest power of two that is not above the digit count of the quotient.
        var digits = BigInteger.Log10(BigInteger.Abs(quotient)) + 1;
        var chunk = 1;
        while (chunk * 2 <= digits)
        {
            chunk <<= 1;
        }

        for (; chunk >= 1; chunk >>= 1)
        {
            var power = BigInteger.Pow(10, chunk);
            while (true)
            {
                var next = BigInteger.DivRem(quotient, power, out var remainder);
                if (!remainder.IsZero)
                {
                    break;
                }

                quotient = next;
                scale -= chunk;
            }
        }
    }
}
