namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:items-at</c> (Functions and Operators 4.0, 2.1.8): the items of the input at the listed positions, in the order of the positions;
/// a position outside the input is ignored and a repeated position repeats the item.
/// </summary>
internal sealed class ItemsAtFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="ItemsAtFunction"/> class.</summary>
    public ItemsAtFunction()
        : base("items-at", 2, 2, [Items, new XPathParameterType(XPathItemType.Integer, Occurrence.ZeroOrMore)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var input = invocation.Arguments[0];
        var at = invocation.Arguments[1];
        var result = new List<XdmItem>(at.Count);
        for (var i = 0; i < at.Count; i++)
        {
            if (at[i].TryGetInteger(out var position) && position >= 1 && position <= input.Count)
            {
                result.Add(input[(int)(position - 1)]);
            }
        }

        if (result.Count > 0)
        {
            invocation.Result = XdmSequence.FromOwnedArray([.. result]);
        }

        return XPathEvaluationStatus.Ok;
    }
}
