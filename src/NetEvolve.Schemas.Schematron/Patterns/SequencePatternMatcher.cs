namespace NetEvolve.Schemas.Schematron.Patterns;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A sequence pattern with an occurrence indicator (draft, "Matching Sequences").</summary>
/// <param name="isEmpty">Whether the pattern is <c>empty-sequence()</c>.</param>
/// <param name="pattern">The pattern every item must match; <see langword="null"/> for <c>empty-sequence()</c>.</param>
/// <param name="occurrence">The occurrence indicator <c>?</c>, <c>*</c>, or <c>+</c>; zero for exactly one.</param>
internal sealed class SequencePatternMatcher(bool isEmpty, PatternPlan? pattern, char occurrence)
{
    /// <summary>Gets the default priority of the contained pattern, ignoring the occurrence indicator.</summary>
    internal decimal Priority => pattern is null ? 0.5m : LowestOf(pattern);

    /// <summary>Determines whether a value matches the sequence pattern.</summary>
    /// <param name="run">The run that evaluates the predicates.</param>
    /// <param name="items">The items of the value.</param>
    /// <param name="matched">Whether the value matches.</param>
    /// <returns>The status of the evaluation.</returns>
    internal QueryStatus Matches(IQueryRun run, ItemBuffer items, out bool matched)
    {
        matched = false;
        var count = items.Count;
        if (isEmpty)
        {
            matched = count == 0;
            return QueryStatus.Ok;
        }

        var fits = occurrence switch
        {
            '?' => count <= 1,
            '*' => true,
            '+' => count >= 1,
            _ => count == 1,
        };
        if (!fits)
        {
            return QueryStatus.Ok;
        }

        for (var i = 0; i < count; i++)
        {
            var item = items.Get(i);
            var status = PatternMatcher.MatchesItemOf(pattern!, run, in item, out var hit);
            if (status != QueryStatus.Ok || !hit)
            {
                return status;
            }
        }

        matched = true;
        return QueryStatus.Ok;
    }

    private static decimal LowestOf(PatternPlan plan)
    {
        var lowest = plan.Priorities[0];
        for (var i = 1; i < plan.Priorities.Length; i++)
        {
            lowest = Math.Min(lowest, plan.Priorities[i]);
        }

        return lowest;
    }
}
