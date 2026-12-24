namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One entry of a map pattern: the key must be present, and a sequence pattern, when given, must accept its value.</summary>
/// <param name="value">The expression that reads the value of the key from the map; <see langword="null"/> without a value pattern.</param>
/// <param name="pattern">The sequence pattern of the value.</param>
internal sealed class MapEntryMatcher(QueryExpression? value, SequencePatternMatcher? pattern)
{
    internal bool HasValuePattern => pattern is not null;

    internal QueryStatus Matches(IQueryRun run, in XdmItem map, out bool matched)
    {
        matched = true;
        if (value is null || pattern is null)
        {
            return QueryStatus.Ok;
        }

        using var items = new ItemBuffer(MapPatternAlternative.MaxItems);
        var focus = QueryFocus.ForItem(in map, 1, 1);
        var status = run.TryEvaluate(value, in focus, items);
        if (status != QueryStatus.Ok)
        {
            return ItemPatternAlternative.Absorb(run, status, out matched);
        }

        if (items.Overflow)
        {
            matched = false;
            return QueryStatus.Ok;
        }

        return pattern.Matches(run, items, out matched);
    }
}
