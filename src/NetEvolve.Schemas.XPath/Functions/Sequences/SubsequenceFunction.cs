namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:subsequence</c> (Functions and Operators 1.0, 15.1.9): the items whose position <c>p</c> satisfies
/// <c>round($startingLoc) &lt;= p &lt; round($startingLoc) + round($length)</c>, or <c>round($startingLoc) &lt;= p</c> without a
/// length. Under XPath 4.0 a finite argument whose rounded value lies outside the <c>xs:long</c> range raises FOAR0002, because the
/// <c>xs:double</c> arithmetic cannot keep a position beyond 2<sup>53</sup> exact and a wrong window must not be returned silently.
/// The arguments are doubles that are rounded as <c>fn:round</c> rounds, half toward positive infinity, and the comparison is
/// made as written, so NaN selects nothing, an infinite start selects nothing or everything, and an infinite length selects what follows the start.
/// </summary>
internal sealed class SubsequenceFunction : SequenceFunction
{
    // 2^63, the first magnitude beyond the xs:long range; the doubles of the arithmetic are exact integers from 2^53 on.
    private const double LongRange = 9223372036854775808d;

    private readonly bool _xpath4;

    /// <summary>Initializes a new instance of the <see cref="SubsequenceFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, which rejects positions beyond the <c>xs:long</c> range.</param>
    public SubsequenceFunction(bool xpath4)
        : base("subsequence", 2, 3, [Items, OneDouble, xpath4 ? OptionalDouble : OneDouble]) => _xpath4 = xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var source = invocation.Arguments[0];
        _ = invocation.Arguments[1][0].TryGetDouble(out var startArgument);
        var start = Round(startArgument);
        var end = double.PositiveInfinity;
        if (invocation.Arguments.Length > 2 && !invocation.Arguments[2].IsEmpty)
        {
            _ = invocation.Arguments[2][0].TryGetDouble(out var lengthArgument);
            var length = Round(lengthArgument);
            if (_xpath4 && (IsBeyondLong(start) || IsBeyondLong(length)))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOAR0002);
            }

            end = start + length;
        }
        else if (_xpath4 && IsBeyondLong(start))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOAR0002);
        }

        // NaN selects nothing: every comparison of the specification is false. The window is the positions from first up to, not including, stop.
        if (double.IsNaN(start) || double.IsNaN(end))
        {
            return XPathEvaluationStatus.Ok;
        }

        if (source.IsUnreadLazy)
        {
            invocation.Result = Stream(source, start, end);
            return XPathEvaluationStatus.Ok;
        }

        var count = source.Count;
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
            return XPathEvaluationStatus.Ok;
        }

        if (first == 1 && stop == count + 1)
        {
            invocation.Result = source;
            return XPathEvaluationStatus.Ok;
        }

        var selected = default(XdmItemList);
        try
        {
            for (var position = first; position < stop; position++)
            {
                selected.Add(source[position - 1]);
            }

            invocation.Result = selected.ToSequence();
        }
        finally
        {
            selected.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    private static bool IsBeyondLong(double value) => Math.Abs(value) >= LongRange && !double.IsInfinity(value);

    // An unread lazy source is pulled up to the end of the window and no further: a position p is selected when start <= p < end, so the
    // loop stops at the first position at or after end. An infinite start selects nothing and reads nothing.
    private static XdmSequence Stream(in XdmSequence source, double start, double end)
    {
        if (double.IsPositiveInfinity(start) || end <= 1 || end <= start)
        {
            return XdmSequence.Empty;
        }

        var selected = default(XdmItemList);
        try
        {
            using var cursor = source.Open();
            for (long position = 1; position < end && cursor.MoveNext(); position++)
            {
                if (position >= start)
                {
                    selected.Add(cursor.Current);
                }
            }

            return selected.ToSequence();
        }
        finally
        {
            selected.Dispose();
        }
    }

    // fn:round: the closest integer, half toward positive infinity. The fraction is read from the floor, so that no value is
    // pushed over a boundary by an addition (0.49999999999999994 rounds to 0).
    internal static double Round(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return value;
        }

        var floor = Math.Floor(value);
        return value - floor >= 0.5 ? floor + 1 : floor;
    }
}
