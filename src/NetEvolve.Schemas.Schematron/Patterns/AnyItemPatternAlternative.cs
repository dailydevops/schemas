namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The context item pattern <c>.</c> with predicates: every item, node or not, that the predicates accept.</summary>
/// <param name="priority">The default priority: -1, or 0.5 with predicates.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class AnyItemPatternAlternative(decimal priority, QueryExpression[] predicates)
    : ItemPatternAlternative(priority, predicates)
{
    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        matched = true;
        return QueryStatus.Ok;
    }
}
