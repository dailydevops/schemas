namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>record(N)</c>: a record labeled with the labeled record type <c>N</c> or one of its subtypes.</summary>
/// <param name="priority">The default priority.</param>
/// <param name="type">The test <c>. instance of N</c>.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class RecordPatternAlternative(decimal priority, QueryExpression type, QueryExpression[] predicates)
    : ItemPatternAlternative(priority, predicates)
{
    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        matched = false;
        return item.IsNode ? QueryStatus.Ok : Test(run, type, in item, out matched);
    }
}
