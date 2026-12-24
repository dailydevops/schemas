namespace NetEvolve.Schemas.Schematron.Patterns;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// One item pattern of the XSLT 4.0 draft with its predicates: the context item pattern, an atomic, map, or array pattern.
/// A node is an item too, so the node entry point wraps it and asks the item matcher.
/// </summary>
/// <remarks>
/// A dynamic error or type error while the pattern is evaluated makes the item a non-match (draft, "Errors in Patterns"); only a
/// problem that no code can catch, such as an exhausted work budget, or the circularity error XTDE0640, is passed on.
/// </remarks>
/// <param name="priority">The default priority.</param>
/// <param name="predicates">The predicates, evaluated with the item as a singleton focus.</param>
internal abstract class ItemPatternAlternative(decimal priority, QueryExpression[] predicates)
    : PatternAlternative(priority)
{
    /// <inheritdoc />
    internal sealed override QueryStatus Matches(IQueryRun run, in XPathNode node, out bool matched)
    {
        var item = XdmItem.FromNode(node);
        return MatchesItem(run, in item, out matched);
    }

    /// <inheritdoc />
    internal sealed override QueryStatus MatchesItem(IQueryRun run, in XdmItem item, out bool matched)
    {
        var status = MatchesShape(run, in item, out matched);
        if (status != QueryStatus.Ok || !matched)
        {
            return Absorb(run, status, out matched);
        }

        var focus = QueryFocus.ForItem(in item, 1, 1);
        for (var i = 0; i < predicates.Length; i++)
        {
            status = run.TryEvaluateBoolean(predicates[i], in focus, out matched);
            if (status != QueryStatus.Ok || !matched)
            {
                return Absorb(run, status, out matched);
            }
        }

        matched = true;
        return QueryStatus.Ok;
    }

    /// <summary>Determines whether the item has the shape of the pattern, before the predicates run.</summary>
    /// <param name="run">The run that evaluates the expressions.</param>
    /// <param name="item">The candidate item.</param>
    /// <param name="matched">Whether the item has the shape.</param>
    /// <returns>The status of the evaluation.</returns>
    protected abstract QueryStatus MatchesShape(IQueryRun run, in XdmItem item, out bool matched);

    /// <summary>Turns a dynamic error into a non-match.</summary>
    /// <param name="run">The run that holds the problem.</param>
    /// <param name="status">The status of the evaluation.</param>
    /// <param name="matched">Set to <see langword="false"/> when the error is absorbed.</param>
    /// <returns>The status, or <see cref="QueryStatus.Ok"/> for an absorbed error.</returns>
    internal static QueryStatus Absorb(IQueryRun run, QueryStatus status, out bool matched)
    {
        // The circularity error XTDE0640 overrides the rule of the draft (section "Errors in Patterns"), like a problem no code can catch.
        if (status == QueryStatus.Problem && !IsFatal(run.GetProblem()))
        {
            matched = false;
            return QueryStatus.Ok;
        }

        matched = false;
        return status;
    }

    private static bool IsFatal(in SchematronProblem problem) =>
        problem.IsUncatchable || string.Equals(problem.Constraint, "XTDE0640", StringComparison.Ordinal);

    /// <summary>Evaluates a boolean expression with the item as a singleton focus.</summary>
    /// <param name="run">The run that evaluates the expression.</param>
    /// <param name="expression">The expression.</param>
    /// <param name="item">The context item.</param>
    /// <param name="value">The value; <see langword="false"/> after an absorbed error.</param>
    /// <returns>The status.</returns>
    protected static QueryStatus Test(IQueryRun run, QueryExpression expression, in XdmItem item, out bool value)
    {
        var focus = QueryFocus.ForItem(in item, 1, 1);
        var status = run.TryEvaluateBoolean(expression, in focus, out value);
        return status == QueryStatus.Ok ? status : Absorb(run, status, out value);
    }

    /// <summary>Evaluates an expression into a buffer with the item as a singleton focus.</summary>
    /// <param name="run">The run that evaluates the expression.</param>
    /// <param name="expression">The expression.</param>
    /// <param name="item">The context item.</param>
    /// <param name="items">The buffer that receives the items.</param>
    /// <param name="ok"><see langword="false"/> after an absorbed error or an overflow.</param>
    /// <returns>The status.</returns>
    protected static QueryStatus Collect(
        IQueryRun run,
        QueryExpression expression,
        in XdmItem item,
        ItemBuffer items,
        out bool ok
    )
    {
        var focus = QueryFocus.ForItem(in item, 1, 1);
        var status = run.TryEvaluate(expression, in focus, items);
        if (status != QueryStatus.Ok)
        {
            return Absorb(run, status, out ok);
        }

        ok = !items.Overflow;
        return QueryStatus.Ok;
    }
}
