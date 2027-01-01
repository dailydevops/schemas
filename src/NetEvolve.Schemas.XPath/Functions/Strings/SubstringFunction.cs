namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using System.Numerics;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:substring</c> (Functions and Operators 1.0, 7.4.3): the characters whose position <c>p</c> satisfies
/// <c>round($startingLoc) &lt;= p &lt; round($startingLoc) + round($length)</c>, or <c>round($startingLoc) &lt;= p</c> without a length.
/// Positions count code points, starting at 1. The arguments are doubles that are rounded as <c>fn:round</c> rounds (half toward
/// positive infinity) and compared as written, so NaN selects nothing, an infinite start selects nothing or everything, and an infinite
/// length selects what follows the start.
/// Under XPath 4.0 the start and the length are <c>xs:numeric</c>, and the length may be the empty sequence, which selects what follows the start.
/// An <c>xs:integer</c> or <c>xs:decimal</c> argument is rounded and added exactly, so a value beyond the precision of a double changes no result; a call
/// that has a double or a float argument computes as before.
/// </summary>
internal sealed class SubstringFunction : TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="SubstringFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, which takes <c>xs:numeric</c> arguments and an optional length.</param>
    public SubstringFunction(bool xpath4 = false)
        : base(
            "substring",
            2,
            3,
            xpath4 ? [OptionalString, OneNumeric, OptionalNumeric] : [OptionalString, OneDouble, OneDouble]
        ) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var source = Text(invocation.Arguments[0]);
        if (_xpath4)
        {
            return InvokeNumeric(ref invocation, source);
        }

        _ = invocation.Arguments[1][0].TryGetDouble(out var startArgument);
        var start = SubsequenceFunction.Round(startArgument);
        var end = double.PositiveInfinity;
        if (invocation.Arguments.Length > 2)
        {
            _ = invocation.Arguments[2][0].TryGetDouble(out var lengthArgument);
            end = start + SubsequenceFunction.Round(lengthArgument);
        }

        Return(ref invocation, Window(source, start, end));
        return XPathEvaluationStatus.Ok;
    }

    // XPath 4.0: exact arithmetic when neither argument is a double or a float, the arithmetic of doubles otherwise.
    private static XPathEvaluationStatus InvokeNumeric(ref XPathFunctionCall invocation, string source)
    {
        var startItem = invocation.Arguments[1][0];
        var hasLength = invocation.Arguments.Length > 2 && !invocation.Arguments[2].IsEmpty;
        var lengthItem = hasLength ? invocation.Arguments[2][0] : default;
        var exactLength = BigInteger.Zero;
        if (
            TryRoundExactly(startItem, out var exactStart)
            && (!hasLength || TryRoundExactly(lengthItem, out exactLength))
        )
        {
            var from = Clamp(exactStart);
            var to = hasLength ? Clamp(exactStart + exactLength) : long.MaxValue;
            Return(ref invocation, WindowOf(source, from, to));
            return XPathEvaluationStatus.Ok;
        }

        _ = NumericPromotion.TryToDouble(startItem, out var startArgument);
        var start = SubsequenceFunction.Round(startArgument);
        var end = double.PositiveInfinity;
        if (hasLength)
        {
            _ = NumericPromotion.TryToDouble(lengthItem, out var lengthArgument);
            end = start + SubsequenceFunction.Round(lengthArgument);
        }

        Return(ref invocation, Window(source, start, end));
        return XPathEvaluationStatus.Ok;
    }

    // The integer closest to an xs:integer or xs:decimal value, half toward positive infinity, computed without loss.
    private static bool TryRoundExactly(in XdmItem item, out BigInteger rounded)
    {
        if (item.TryGetBigInteger(out rounded))
        {
            return true;
        }

        if (!item.TryGetDecimal(out var value))
        {
            return false;
        }

        if (value.Scale <= 0)
        {
            rounded = value.Mantissa * BigInteger.Pow(10, -value.Scale);
            return true;
        }

        // floor(x + 1/2) = floor((2m + 10^s) / (2 * 10^s)) for the mantissa m and the scale s.
        var unit = BigInteger.Pow(10, value.Scale);
        var numerator = (2 * value.Mantissa) + unit;
        var denominator = 2 * unit;
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        rounded = remainder.Sign < 0 ? quotient - 1 : quotient;
        return true;
    }

    private static long Clamp(BigInteger value) =>
        value > long.MaxValue ? long.MaxValue
        : value < long.MinValue ? long.MinValue
        : (long)value;

    // The window of exact positions; a position beyond the range of a string is clamped, and so the result does not change.
    private static string WindowOf(string source, long start, long end) =>
        Window(source, start, end == long.MaxValue ? double.PositiveInfinity : end);

    // The positions from start up to, not including, end: NaN selects nothing, the window is clamped to 1 to count + 1.
    private static string Window(string source, double start, double end)
    {
        if (double.IsNaN(start) || double.IsNaN(end))
        {
            return string.Empty;
        }

        var count = CodePoints.Count(source.AsSpan());
        var first =
            start <= 1 ? 1
            : start > count ? count + 1
            : (int)start;
        var stop =
            end > count ? count + 1
            : end <= 1 ? 1
            : (int)end;
        if (stop <= first)
        {
            return string.Empty;
        }

        if (first == 1 && stop == count + 1)
        {
            return source;
        }

        // Without a surrogate pair a position is a code unit; with one, the offsets are found by reading code points.
        if (count == source.Length)
        {
            return source.Substring(first - 1, stop - first);
        }

        var span = source.AsSpan();
        var offset = 0;
        for (var position = 1; position < first; position++)
        {
            _ = CodePoints.Next(span, ref offset);
        }

        var from = offset;
        for (var position = first; position < stop; position++)
        {
            _ = CodePoints.Next(span, ref offset);
        }

        return source.Substring(from, offset - from);
    }
}
