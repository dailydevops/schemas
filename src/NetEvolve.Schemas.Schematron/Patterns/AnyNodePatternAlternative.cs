namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The context item pattern <c>.</c> (XSLT 3.0 section 5.5): every node matches, whatever its kind. It is the inner pattern
/// of a predicate pattern such as <c>.[@k]</c>.
/// </summary>
/// <remarks>
/// The default priority is 0.5, as for every pattern that is not a single step. Under <c>xslt4</c> it is -1 (XSLT 4.0 draft,
/// "Default Priority for Simple Patterns").
/// </remarks>
/// <param name="priority">The default priority.</param>
internal sealed class AnyNodePatternAlternative(decimal priority = 0.5m) : PatternAlternative(priority)
{
    /// <inheritdoc />
    internal override QueryStatus Matches(IQueryRun run, in XPathNode node, out bool matched)
    {
        matched = true;
        return QueryStatus.Ok;
    }
}
