namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:parse-integer</c> (Functions and Operators 4.0): the integer that a string spells in a radix of 2 to 36. The empty sequence gives the
/// empty sequence, and an empty radix is 10.
/// </summary>
/// <remarks>
/// Whitespace (space, tab, carriage return, and line feed) and underscores are dropped wherever they occur, then an optional sign and at least one
/// digit remain; the digits are ASCII letters and numbers, in either case, each below the radix. A value of more than
/// <see cref="XsdDecimal.DefaultMaxDigits"/> digits is an implementation limit (FOCA0003), as for the cast to <c>xs:integer</c>.
/// </remarks>
internal sealed class ParseIntegerFunction : Delta4Function
{
    private const int DefaultRadix = 10;

    /// <summary>Initializes a new instance of the <see cref="ParseIntegerFunction"/> class.</summary>
    public ParseIntegerFunction()
        : base(
            "parse-integer",
            1,
            2,
            [OptionalString, new XPathParameterType(XPathItemType.Integer, Occurrence.ZeroOrOne)]
        ) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The radix is not between 2 and 36 (FORG0011), the value is not an integer in the radix (FORG0012), or it has too many digits (FOCA0003).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var radix = (long)DefaultRadix;
        if (invocation.Arguments.Length > 1 && invocation.Arguments[1].Count > 0)
        {
            _ = invocation.Arguments[1][0].TryGetInteger(out radix);
        }

        if (radix < 2 || radix > 36)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORG0011);
        }

        var input = invocation.Arguments[0];
        if (input.Count == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        var text = input[0].TryGetString(out var value) ? value ?? string.Empty : string.Empty;
        invocation.Context.Charge(text.Length);
        invocation.Result = XdmSequence.Create(XdmItem.FromBigInteger(Parse(text, (int)radix)));
        return XPathEvaluationStatus.Ok;
    }

    private static BigInteger Parse(string text, int radix)
    {
        var negative = false;
        var signSeen = false;
        var digits = 0;
        var small = 0L;
        var big = BigInteger.Zero;
        var useBig = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is ' ' or '\t' or '\r' or '\n' or '_')
            {
                continue;
            }

            if (digits == 0 && !signSeen && c is '+' or '-')
            {
                signSeen = true;
                negative = c == '-';
                continue;
            }

            var value = DigitValue(c);
            if (value < 0 || value >= radix)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FORG0012);
            }

            if (++digits > XsdDecimal.DefaultMaxDigits)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOCA0003);
            }

            if (!useBig)
            {
                // 36^12 stays below 2^63, so twelve digits fit in the small accumulator before the switch to BigInteger.
                if (digits > 12)
                {
                    big = small;
                    useBig = true;
                }
                else
                {
                    small = (small * radix) + value;
                    continue;
                }
            }

            big = (big * radix) + value;
        }

        if (digits == 0)
        {
            throw XPathErrors.Exception(XPathErrorCodes.FORG0012);
        }

        var magnitude = useBig ? big : small;
        return negative ? -magnitude : magnitude;
    }

    private static int DigitValue(char c) =>
        c switch
        {
            >= '0' and <= '9' => c - '0',
            >= 'a' and <= 'z' => c - 'a' + 10,
            >= 'A' and <= 'Z' => c - 'A' + 10,
            _ => -1,
        };
}
