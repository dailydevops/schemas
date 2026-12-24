namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>One alternative of a union pattern: a path, or one of the XSLT 3.0 forms built on paths.</summary>
/// <param name="priority">The default priority of the alternative.</param>
internal abstract class PatternAlternative(decimal priority)
{
    /// <summary>Gets the default priority of the alternative (XSLT 2.0 section 6.4).</summary>
    internal decimal Priority { get; } = priority;

    /// <summary>Determines whether the node matches the alternative.</summary>
    /// <param name="run">The run that evaluates the predicates.</param>
    /// <param name="node">The candidate node.</param>
    /// <param name="matched">Whether the node matches.</param>
    /// <returns>The status of the evaluation.</returns>
    internal abstract QueryStatus Matches(IQueryRun run, in XPathNode node, out bool matched);

    /// <summary>
    /// Determines whether an item matches the alternative (XSLT 4.0 draft: a pattern can match any item). A path pattern matches a
    /// node only, so the default asks the node overload and rejects every other item.
    /// </summary>
    /// <param name="run">The run that evaluates the predicates.</param>
    /// <param name="item">The candidate item.</param>
    /// <param name="matched">Whether the item matches.</param>
    /// <returns>The status of the evaluation.</returns>
    internal virtual QueryStatus MatchesItem(IQueryRun run, in XdmItem item, out bool matched)
    {
        if (item.TryGetNode(out var node))
        {
            return Matches(run, in node, out matched);
        }

        matched = false;
        return QueryStatus.Ok;
    }
}
