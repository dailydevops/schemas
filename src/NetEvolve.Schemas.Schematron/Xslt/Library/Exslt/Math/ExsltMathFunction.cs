namespace NetEvolve.Schemas.Schematron.Xslt.Library.Exslt.Math;

using System;
using System.Globalization;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One function of the EXSLT Math module (<c>http://exslt.org/math</c>): <c>abs</c>, <c>sqrt</c>, <c>power</c>, <c>constant</c>,
/// <c>log</c>, <c>exp</c>, <c>sin</c>, <c>cos</c>, <c>tan</c>, <c>asin</c>, <c>acos</c>, <c>atan</c>, <c>atan2</c>, <c>min</c>, and <c>max</c>. The arguments arrive converted to <c>xs:double</c> by the function conversion rules.
/// </summary>
/// <remarks>
/// Limitations: <c>math:min</c> and <c>math:max</c> return NaN for an empty sequence and for a value that is not a number, as the module
/// says. <c>math:constant</c> knows PI, E, SQRRT2, LN2, LN10, LOG2E, and SQRT1_2; any other name is NaN. The precision rounds half away
/// from zero. <c>math:power</c> uses the IEEE special cases of the XPath <c>math:pow</c>, so it gives the same result on every target
/// framework. <c>math:random</c> is not implemented (it is not deterministic) and raises XPST0017. The node-set functions
/// <c>highest</c> and <c>lowest</c> are <see cref="ExsltMathNodeFunction"/>.
/// </remarks>
internal sealed class ExsltMathFunction : XPathFunction
{
    private static readonly XPathParameterType One = new(XPathItemType.Double, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Text = new(XPathItemType.String, Occurrence.ExactlyOne);
    private static readonly XPathParameterType Many = new(XPathItemType.AnyAtomic, Occurrence.ZeroOrMore);

    private readonly Func<XdmSequence[], double> _body;

    private ExsltMathFunction(string name, Func<XdmSequence[], double> body, params XPathParameterType[] parameters)
        : base(ExsltMath.Name(name), parameters.Length, parameters.Length, parameters) => _body = body;

    internal static ExsltMathFunction[] Create() =>
        [
            new("abs", a => System.Math.Abs(Number(a[0])), One),
            new("sqrt", a => System.Math.Sqrt(Number(a[0])), One),
            new("power", a => Power(Number(a[0]), Number(a[1])), One, One),
            new("log", a => System.Math.Log(Number(a[0])), One),
            new("exp", a => System.Math.Exp(Number(a[0])), One),
            new("sin", a => System.Math.Sin(Number(a[0])), One),
            new("cos", a => System.Math.Cos(Number(a[0])), One),
            new("tan", a => System.Math.Tan(Number(a[0])), One),
            new("asin", a => System.Math.Asin(Number(a[0])), One),
            new("acos", a => System.Math.Acos(Number(a[0])), One),
            new("atan", a => System.Math.Atan(Number(a[0])), One),
            new("atan2", a => System.Math.Atan2(Number(a[0]), Number(a[1])), One, One),
            new("constant", a => Constant(a[0], Number(a[1])), Text, One),
            new("min", a => Extreme(a[0], min: true), Many),
            new("max", a => Extreme(a[0], min: false), Many),
        ];

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments.ToArray();
        invocation.Result = XdmSequence.Create(XdmItem.FromDouble(_body(arguments)));
        return XPathEvaluationStatus.Ok;
    }

    // System.Math.Pow differs between target frameworks for pow(1, NaN) and pow(-1, +-INF); IEEE 754 says 1 for both, as the XPath math:pow does.
    private static double Power(double x, double y) =>
        x == 1d || y == 0d || (x == -1d && double.IsInfinity(y)) ? 1d : System.Math.Pow(x, y);

    private static double Number(XdmSequence sequence) =>
        sequence.Count == 1 && sequence[0].TryGetDouble(out var value) ? value : double.NaN;

    /// <summary>Converts the string value of a node to a number as the XPath <c>number</c> function does; NaN when it is not a number.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The number.</returns>
    internal static double ParseNumber(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

    private static bool TryNumber(XdmItem item, out double value)
    {
        if (item.TryGetDouble(out value))
        {
            return true;
        }

        if (item.TryGetInteger(out var integer))
        {
            value = integer;
            return true;
        }

        // Untyped values (the atomized text of nodes) and strings parse as numbers; anything else is not a number.
        return (item.TryGetUntypedAtomic(out var text) || item.TryGetString(out text))
            && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static double Extreme(XdmSequence sequence, bool min)
    {
        if (sequence.IsEmpty)
        {
            return double.NaN;
        }

        var result = min ? double.PositiveInfinity : double.NegativeInfinity;
        for (var i = 0; i < sequence.Count; i++)
        {
            if (!TryNumber(sequence[i], out var value) || double.IsNaN(value))
            {
                return double.NaN;
            }

            result = min ? System.Math.Min(result, value) : System.Math.Max(result, value);
        }

        return result;
    }

    private static double Constant(XdmSequence name, double precision)
    {
        string? text = null;
        _ = name.Count == 1 && name[0].TryGetString(out text);
        var value = text switch
        {
            "PI" => System.Math.PI,
            "E" => System.Math.E,
            "SQRRT2" => System.Math.Sqrt(2),
            "LN2" => System.Math.Log(2),
            "LN10" => System.Math.Log(10),
            "LOG2E" => 1 / System.Math.Log(2),
            "SQRT1_2" => System.Math.Sqrt(0.5),
            _ => double.NaN,
        };
        if (double.IsNaN(value) || double.IsNaN(precision) || precision < 0 || precision > 15)
        {
            return value;
        }

        return System.Math.Round(value, (int)precision, MidpointRounding.AwayFromZero);
    }
}
