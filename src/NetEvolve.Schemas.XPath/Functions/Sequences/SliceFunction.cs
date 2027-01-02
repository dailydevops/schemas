namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:slice</c> (Functions and Operators 4.0, 2.1.12): the items of the input at the positions from <c>$start</c> to <c>$end</c>
/// (inclusive) in steps of <c>$step</c>. A zero or empty argument takes its default, a negative position counts from the end, and the
/// step is inferred from the order of the bounds when it is zero. A negative step reads the input in reverse.
/// </summary>
/// <remarks>
/// Limitation: an <c>xs:integer</c> argument beyond the <c>xs:long</c> range is read as the nearest end of that range, which selects the
/// same items as the exact value because no input has that many items, except that the alignment of the positions of a step then follows
/// the clamped start. A position inside the range is exact, so the alignment of a step is kept there.
/// </remarks>
internal sealed class SliceFunction : Xpath4SequenceFunction
{
    private const long Limit = long.MaxValue;

    private static readonly XPathParameterType OptionalInteger = new(XPathItemType.Integer, Occurrence.ZeroOrOne);

    /// <summary>Initializes a new instance of the <see cref="SliceFunction"/> class.</summary>
    public SliceFunction()
        : base("slice", 1, 4, [Items, OptionalInteger, OptionalInteger, OptionalInteger]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        if (
            input.IsUnreadLazy
            && TryReadIncrementally(
                input,
                IntegerAt(invocation.Arguments, 1),
                IntegerAt(invocation.Arguments, 2),
                IntegerAt(invocation.Arguments, 3),
                invocation.Context,
                out var incremental
            )
        )
        {
            invocation.Result = incremental;
            return XPathEvaluationStatus.Ok;
        }

        var count = input.Count;
        if (count == 0)
        {
            return XPathEvaluationStatus.Ok;
        }

        var result = default(XdmItemList);
        try
        {
            foreach (
                var position in Positions(
                    count,
                    IntegerAt(invocation.Arguments, 1),
                    IntegerAt(invocation.Arguments, 2),
                    IntegerAt(invocation.Arguments, 3),
                    invocation.Context
                )
            )
            {
                result.Add(input[position]);
            }

            invocation.Result = result.ToSequence();
        }
        finally
        {
            result.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    // An unread lazy input is read only as far as the slice needs (#3390) when no bound counts from the end: such a bound, and the default
    // start of a negative step, are positions from the end, which only the whole input gives. Every other slice is decided from the first
    // items: a bounded one by the prefix up to its highest position, an open-ended forward one as the result is read.
    private static bool TryReadIncrementally(
        in XdmSequence input,
        long start,
        long end,
        long step,
        XPathEvaluationContext context,
        out XdmSequence result
    )
    {
        result = default;
        if (start < 0 || end < 0 || (step < 0 && start == 0))
        {
            return false;
        }

        var first = start == 0 ? 1 : start;
        if (end == 0 && step >= 0)
        {
            result = CapturedSlots.Lazy(OpenEnded(input, first, step, context), context);
            return true;
        }

        // The highest position that is selected, or the first one for a slice that reads backwards. The positions of such a slice do not depend on
        // the size of the input as long as the input has that many items; when it has fewer, the prefix is the whole input.
        var reach = step < 0 ? start : (step == 0 ? Math.Max(first, end) : end);
        var prefix = default(XdmItemList);
        try
        {
            using (var cursor = input.Open())
            {
                for (long read = 0; read < reach && cursor.MoveNext(); read++)
                {
                    prefix.Add(cursor.Current);
                }
            }

            var buffered = prefix.ToSequence();
            var selected = default(XdmItemList);
            try
            {
                foreach (var position in Positions(buffered.Count, start, end, step, context))
                {
                    selected.Add(buffered[position]);
                }

                result = selected.ToSequence();
            }
            finally
            {
                selected.Dispose();
            }
        }
        finally
        {
            prefix.Dispose();
        }

        return true;
    }

    // A slice that runs forward to the end of the input: the items from the first position on, every step-th one. Without a step the input
    // gives it: an input that has fewer items than the first position reads backward (the bounds are then in the wrong order), which selects the last item.
    private static IEnumerable<XdmItem> OpenEnded(
        XdmSequence input,
        long first,
        long step,
        XPathEvaluationContext context
    )
    {
        var stride = step == 0 ? 1 : step;
        long position = 0;
        var next = first;
        var last = default(XdmItem);
        using var cursor = input.Open();
        while (cursor.MoveNext())
        {
            position++;
            last = cursor.Current;
            if (position == next)
            {
                context.Charge(1);
                yield return last;
                next += stride;
            }
        }

        // The input ended before the first position, so its count is known now.
        if (step == 0 && position is > 0 && position < first)
        {
            context.Charge(1);
            yield return last;
        }
    }

    /// <summary>Gives the zero-based positions that a slice selects, in the order of the result; <c>array:slice</c> selects its members the same way.</summary>
    /// <param name="count">The number of items.</param>
    /// <param name="start">The first position, or zero for the default.</param>
    /// <param name="end">The last position, or zero for the default.</param>
    /// <param name="step">The step, or zero for the step that the order of the bounds infers.</param>
    /// <param name="context">The evaluation context, which is charged one unit for each position.</param>
    /// <returns>The positions.</returns>
    internal static IEnumerable<int> Positions(
        int count,
        long start,
        long end,
        long step,
        XPathEvaluationContext context
    )
    {
        var first = ResolveStart(start, step, count);
        var last = ResolveEnd(end, step, count);
        var stride =
            step != 0 ? step
            : last >= first ? 1
            : -1;

        // A negative step is the slice of the reversed input with the negated bounds and step (a positive step), so the bounds are resolved again.
        var reversed = stride < 0;
        if (reversed)
        {
            first = ResolveStart(-first, 1, count);
            last = ResolveEnd(-last, 1, count);
            stride = -stride;
        }

        // The first position at or after 1 whose distance from the first one is a multiple of the step; the wrap-around of the
        // unchecked product is harmless, because the position itself lies between 1 and the step.
        var position = first;
        if (first < 1)
        {
            var distance = 1 - first;
            var steps = (distance / stride) + (distance % stride == 0 ? 0 : 1);
            position = unchecked(first + (steps * stride));
        }

        while (position <= last && position <= count)
        {
            context.Charge(1);
            yield return (int)(reversed ? count - position : position - 1);
            if (position > count - stride)
            {
                break;
            }

            position += stride;
        }
    }

    private static long ResolveStart(long start, long step, long count) =>
        start == 0 ? (step < 0 ? count : 1)
        : start < 0 ? count + start + 1
        : start;

    private static long ResolveEnd(long end, long step, long count) =>
        end == 0 ? (step < 0 ? 1 : count)
        : end < 0 ? count + end + 1
        : end;

    internal static long IntegerAt(ReadOnlySpan<XdmSequence> arguments, int index)
    {
        if (
            index >= arguments.Length
            || arguments[index].IsEmpty
            || !arguments[index][0].TryGetBigInteger(out var value)
        )
        {
            return 0;
        }

        // The step is never negated at its minimum: a step of that magnitude selects only the first position, as the one before it does.
        var lowest = index == 3 ? -Limit : long.MinValue;
        return value > Limit ? Limit
            : value < lowest ? lowest
            : (long)value;
    }
}
