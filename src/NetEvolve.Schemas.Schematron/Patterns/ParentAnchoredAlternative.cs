namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// A parenthesized pattern of single steps that ends a path (<c>a/(b | c)</c>, XSLT 3.0 section 5.5, #1494): the node
/// matches the inner pattern, and its parent, or after <c>//</c> one of its ancestors, matches the lead pattern.
/// </summary>
/// <remarks>The default priority is 0.5. The inner pattern must consist of single steps, which the builder checks.</remarks>
internal sealed class ParentAnchoredAlternative(PatternAlternative lead, PatternAlternative inner, bool ancestors)
    : PatternAlternative(0.5m)
{
    /// <inheritdoc />
    internal override QueryStatus Matches(IQueryRun run, in XPathNode node, out bool matched)
    {
        var status = inner.Matches(run, in node, out matched);
        if (status != QueryStatus.Ok || !matched)
        {
            matched = false;
            return status;
        }

        matched = false;
        for (var candidate = node.Parent(); !candidate.IsEmpty(); candidate = candidate.Parent())
        {
            status = lead.Matches(run, in candidate, out matched);
            if (status != QueryStatus.Ok || matched || !ancestors)
            {
                return status;
            }
        }

        return QueryStatus.Ok;
    }
}
