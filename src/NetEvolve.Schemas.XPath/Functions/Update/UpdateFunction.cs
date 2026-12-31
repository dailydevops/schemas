namespace NetEvolve.Schemas.XPath.Functions.Update;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:update</c> (Functions and Operators 4.0): a copy of a tree in which the selected nodes are deleted, replaced, renamed,
/// given a new value, or get new siblings. The supplied value is never modified, nothing outside of it is read, and the work and the
/// size of the result are bound by the limits of the evaluation.
/// </summary>
/// <remarks>Limitation: a node of the result is untyped; schema type annotations are not carried over, even when no node is selected.</remarks>
internal sealed class UpdateFunction : Delta4Function
{
    public UpdateFunction()
        : base("update", 3, 3, [Items, Items, Items]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var context = invocation.Context;
        var value = invocation.Arguments[0];
        var select = Callbacks.Require(invocation.Arguments[1], 1);
        var actions = new UpdateActions(invocation.Arguments[2]);

        if (value.Count != 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var item = value[0];
        var isNode = item.TryGetNode(out var node);
        var isJNode = item.TryGetJNode(out _);
        if (!isNode && !isJNode && !XdmArray.TryGet(item, out _) && !XdmMap.TryRead(value, out _))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var origin = isNode || isJNode ? item : XdmItem.FromJNode(new XPathJNode(XdmJNode.CreateRoot(value)));
        var selected = Callbacks.Call(select, context, [XdmSequence.Create(origin)]);

        if (!isNode)
        {
            _ = origin.TryGetJNode(out var jnode);
            var result = new JNodeUpdate(context, actions).Run(jnode.Node, selected);
            invocation.Result = isJNode ? XdmSequence.Create(XdmItem.FromJNode(new XPathJNode(result))) : result.Value;
            return XPathEvaluationStatus.Ok;
        }

        try
        {
            var result = new XNodeUpdate(context, actions).Run(node.Node, selected);
            invocation.Result = XdmSequence.Create(XdmItem.FromNode(new XPathNode(result)));
            return XPathEvaluationStatus.Ok;
        }
        catch (NodeConstructionException failure)
        {
            throw failure.Code switch
            {
                NodeConstructionException.WorkBudgetExceeded => XPathLimitErrors.WorkBudget(
                    context.WorkBudget?.Limit ?? 0
                ),
                NodeConstructionException.NodeCountExceeded => XPathLimitErrors.SequenceSize(
                    context.Limits.MaxSequenceSize,
                    default
                ),
                _ => XPathErrors.Exception(XPathErrorCodes.FOUP0004),
            };
        }
    }
}
