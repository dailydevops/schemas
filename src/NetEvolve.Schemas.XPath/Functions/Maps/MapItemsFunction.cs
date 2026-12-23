namespace NetEvolve.Schemas.XPath.Functions.Maps;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>map:items</c> (Functions and Operators 4.0, baseline f0c99407): the values of the entries of a map, concatenated in entry order; the same as <c>$map?*</c>.</summary>
internal sealed class MapItemsFunction : Xpath4MapFunction
{
    private static readonly SourceSpan NoLocation = new(-1, 0);

    /// <summary>Initializes a new instance of the <see cref="MapItemsFunction"/> class.</summary>
    public MapItemsFunction()
        : base("items", 1, OneItem) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var entries = RequireMap(invocation.Arguments[0]).Entries();
        var items = new List<XdmItem>();
        foreach (var entry in entries)
        {
            invocation.Context.Charge(1);
            for (var i = 0; i < entry.Value.Count; i++)
            {
                items.Add(entry.Value[i]);
            }

            invocation.Context.Limits.ThrowIfSequenceTooLarge(items.Count, NoLocation);
        }

        invocation.Result = XdmSequence.FromOwnedArray(items.ToArray());
        return XPathEvaluationStatus.Ok;
    }
}
