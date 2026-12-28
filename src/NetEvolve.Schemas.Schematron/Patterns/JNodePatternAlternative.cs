namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// A JNode pattern (draft, "JNode Patterns"): a JNode whose key equals the selector constant under <c>fn:atomic-equal</c>, or any key for
/// the selector <c>*</c>, and whose value matches the sequence pattern.
/// </summary>
/// <param name="priority">The default priority.</param>
/// <param name="shape">Tests that the item is a JNode and, for a constant selector, that its key matches the constant.</param>
/// <param name="value">Reads the value of the JNode.</param>
/// <param name="member">The sequence pattern of the value.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class JNodePatternAlternative(
    decimal priority,
    QueryExpression shape,
    QueryExpression value,
    SequencePatternMatcher member,
    QueryExpression[] predicates
) : ItemPatternAlternative(priority, predicates)
{
    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        var status = Test(run, shape, in item, out matched);
        if (status != QueryStatus.Ok || !matched)
        {
            return status;
        }

        using var items = new ItemBuffer(MapPatternAlternative.MaxItems);
        status = Collect(run, value, in item, items, out var ok);
        if (status != QueryStatus.Ok || !ok)
        {
            matched = false;
            return status;
        }

        return member.Matches(run, items, out matched);
    }
}
