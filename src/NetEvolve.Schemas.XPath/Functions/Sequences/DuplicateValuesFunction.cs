namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:duplicate-values</c> (Functions and Operators 4.0, 2.2.6): the items that equal exactly one item before them, under the
/// equality of <c>fn:distinct-values</c> in the collation, so a value that occurs twice is returned once, at its second occurrence, and the
/// result is in the order of those second occurrences.
/// </summary>
internal sealed class DuplicateValuesFunction : Xpath4SequenceFunction, ICollationAware
{
    private static readonly XPathParameterType OptionalCollation = new(XPathItemType.String, Occurrence.ZeroOrOne);

    /// <summary>Initializes a new instance of the <see cref="DuplicateValuesFunction"/> class.</summary>
    public DuplicateValuesFunction()
        : base("duplicate-values", 1, 2, [Atomics, OptionalCollation]) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">The collation is not registered (FOCH0002).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 1);

        var items = invocation.Arguments[0];
        var count = items.Count;
        if (count < 2)
        {
            return XPathEvaluationStatus.Ok;
        }

        var exact = true;
        for (var i = 0; i < count && exact; i++)
        {
            exact = items[i].Kind is not (XdmItemKind.XsFloat or XdmItemKind.XsDouble);
        }

        var seen = new Dictionary<XdmItem, int>(
            AtomicEquality.CreateDistinctComparer(invocation.Context, collation, exact, exactComparison: true)
        );
        var kept = default(XdmItemList);
        try
        {
            for (var i = 0; i < count; i++)
            {
                invocation.Context.Charge(1);
                var item = items[i];
                _ = seen.TryGetValue(item, out var earlier);
                seen[item] = earlier + 1;
                if (earlier == 1)
                {
                    kept.Add(item);
                }
            }

            invocation.Result = kept.ToSequence();
        }
        finally
        {
            kept.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
