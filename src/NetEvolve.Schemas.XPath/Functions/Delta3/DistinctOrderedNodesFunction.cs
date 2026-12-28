namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:distinct-ordered-nodes</c> (Functions and Operators 4.0): the generic nodes of the argument in document order without duplicates.
/// The XNodes come before the JNodes, and each model keeps its own order (slice 5 of #3011); an item that is no generic node is XPTY0004.
/// </summary>
internal sealed class DistinctOrderedNodesFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="DistinctOrderedNodesFunction"/> class.</summary>
    public DistinctOrderedNodesFunction()
        : base("distinct-ordered-nodes", 1, 1, [Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        var items = new XdmItem[argument.Count];
        argument.CopyTo(items);
        for (var i = 0; i < items.Length; i++)
        {
            if (!items[i].IsGNode)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(GNodeOrder.SortDistinct(items).ToArray());
        return XPathEvaluationStatus.Ok;
    }
}
