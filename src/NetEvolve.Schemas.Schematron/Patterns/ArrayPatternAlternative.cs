namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>An array pattern (draft, "Array Patterns"): an array every member of which matches the sequence pattern.</summary>
/// <param name="priority">The default priority.</param>
/// <param name="isArray">The test that the item is an array.</param>
/// <param name="split">Splits the array into arrays of one member.</param>
/// <param name="members">Reads the member of an array of one member.</param>
/// <param name="member">The sequence pattern of the members.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class ArrayPatternAlternative(
    decimal priority,
    QueryExpression isArray,
    QueryExpression split,
    QueryExpression members,
    SequencePatternMatcher member,
    QueryExpression[] predicates
) : ItemPatternAlternative(priority, predicates)
{
    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        var status = Test(run, isArray, in item, out matched);
        if (status != QueryStatus.Ok || !matched)
        {
            return status;
        }

        using var parts = new ItemBuffer(MapPatternAlternative.MaxItems);
        status = Collect(run, split, in item, parts, out var ok);
        if (status != QueryStatus.Ok || !ok)
        {
            matched = false;
            return status;
        }

        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts.Get(i);
            using var value = new ItemBuffer(MapPatternAlternative.MaxItems);
            status = Collect(run, members, in part, value, out ok);
            if (status != QueryStatus.Ok || !ok)
            {
                matched = false;
                return status;
            }

            status = member.Matches(run, value, out matched);
            if (status != QueryStatus.Ok || !matched)
            {
                return status;
            }
        }

        matched = true;
        return QueryStatus.Ok;
    }
}
