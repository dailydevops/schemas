namespace NetEvolve.Schemas.Schematron.Patterns;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>atomic(T1 | T2)</c>: an atomic item of one of the types, derived types included.</summary>
/// <param name="priority">The default priority.</param>
/// <param name="types">One <c>. instance of T</c> test per type.</param>
/// <param name="predicates">The predicates.</param>
internal sealed class AtomicPatternAlternative(decimal priority, QueryExpression[] types, QueryExpression[] predicates)
    : ItemPatternAlternative(priority, predicates)
{
    /// <inheritdoc />
    protected override QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched)
    {
        matched = false;
        if (item.IsNode)
        {
            return QueryStatus.Ok;
        }

        for (var i = 0; i < types.Length; i++)
        {
            var status = Test(run, types[i], in item, out matched);
            if (status != QueryStatus.Ok || matched)
            {
                return status;
            }
        }

        return QueryStatus.Ok;
    }
}
