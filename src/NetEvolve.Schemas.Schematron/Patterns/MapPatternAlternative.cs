namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>A map pattern (draft, "Map Patterns"): <c>{}</c>, <c>{*}</c>, or entries with constant keys, optionally open.</summary>
/// <param name="priority">The default priority.</param>
/// <param name="shape">Tests that the item is a map, that every key is present, and that no other key is when the pattern is closed.</param>
/// <param name="entries">The entries that have a value pattern.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class MapPatternAlternative(
    decimal priority,
    QueryExpression shape,
    MapEntryMatcher[] entries,
    QueryExpression[] predicates
) : ItemPatternAlternative(priority, predicates)
{
    /// <summary>The most items that one value of a map entry or one member of an array may hold.</summary>
    internal const int MaxItems = 1_000_000;

    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        var status = Test(run, shape, in item, out matched);
        if (status != QueryStatus.Ok || !matched)
        {
            return status;
        }

        for (var i = 0; i < entries.Length; i++)
        {
            status = entries[i].Matches(run, in item, out matched);
            if (status != QueryStatus.Ok || !matched)
            {
                return status;
            }
        }

        return QueryStatus.Ok;
    }
}
