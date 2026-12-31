namespace NetEvolve.Schemas.XPath.Evaluation.Paths;

using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Flow;

/// <summary>Applies predicates to a list of items (XPath 2.0, 3.2.2): each predicate keeps the items it selects and the next one counts positions among those.</summary>
internal static class PredicateFilter
{
    /// <summary>Filters a list in place.</summary>
    /// <param name="context">The evaluation context; the focus is restored afterwards, also when a predicate raises an error.</param>
    /// <param name="predicates">The predicates, first to last.</param>
    /// <param name="items">The items in the order that positions count in; they keep that order.</param>
    /// <exception cref="XPathException">A predicate value has no effective boolean value (FORG0006), or a predicate raises an error.</exception>
    /// <param name="numericSequences">
    /// XPath 4.0: a sequence of numbers selects the items at those positions (<see cref="PredicateTruth"/>). A predicate that is a range expression
    /// then tests the position against the bounds of the range, so the range is neither built nor checked against the range size limit.
    /// </param>
    public static void Apply(
        XPathEvaluationContext context,
        ExecutableNode[] predicates,
        ref XdmItemList items,
        bool numericSequences = false
    )
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(predicates);

        var outer = context.Focus;
        try
        {
            for (var p = 0; p < predicates.Length && items.Count > 0; p++)
            {
                var size = items.Count;
                var span = items.AsSpan();
                var kept = 0;
                var range = numericSequences ? predicates[p] as RangeNode : null;
                for (var i = 0; i < size; i++)
                {
                    context.Charge(1);
                    var item = span[i];
                    _ = context.EnterFocus(item, i + 1, size);
                    if (
                        range is not null
                            ? InRange(range, context, i + 1)
                            : PredicateTruth.Test(predicates[p].Evaluate(context), i + 1, numericSequences)
                    )
                    {
                        span[kept++] = item;
                    }
                }

                items.Truncate(kept);
            }
        }
        finally
        {
            context.RestoreFocus(outer);
        }
    }

    // The position lies within the bounds of the range; an empty operand or a start behind the end selects nothing.
    private static bool InRange(RangeNode range, XPathEvaluationContext context, int position) =>
        range.TryGetWideBounds(context, out var first, out var last) && first <= position && position <= last;
}
