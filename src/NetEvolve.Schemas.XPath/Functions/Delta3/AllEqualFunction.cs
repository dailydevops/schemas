namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Collations;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:all-equal</c> and <c>fn:all-different</c> (Functions and Operators 4.0, 2.4.2 and 2.4.3): whether the values have at most one
/// distinct value, or no two equal values, under the equality of <c>fn:distinct-values</c> in the collation.
/// </summary>
internal sealed class AllEqualFunction : Delta4Function, ICollationAware
{
    private readonly bool _different;

    /// <summary>Initializes a new instance of the <see cref="AllEqualFunction"/> class.</summary>
    /// <param name="different"><see langword="true"/> for <c>fn:all-different</c>, <see langword="false"/> for <c>fn:all-equal</c>.</param>
    public AllEqualFunction(bool different = false)
        : base(different ? "all-different" : "all-equal", 1, 2, [AtomicItems, OptionalString]) =>
        _different = different;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var collation = invocation.Collations.Resolve(invocation.Arguments, 1);
        var items = invocation.Arguments[0];

        var exact = true;
        for (var i = 0; i < items.Count && exact; i++)
        {
            exact = items[i].Kind is not (XdmItemKind.XsFloat or XdmItemKind.XsDouble);
        }

        var seen = new HashSet<XdmItem>(
            AtomicEquality.CreateDistinctComparer(invocation.Context, collation, exact, exactComparison: true)
        );
        for (var i = 0; i < items.Count; i++)
        {
            invocation.Context.Charge(1);
            _ = seen.Add(items[i]);
        }

        var result = _different ? seen.Count == items.Count : seen.Count <= 1;
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(result));
        return XPathEvaluationStatus.Ok;
    }
}
