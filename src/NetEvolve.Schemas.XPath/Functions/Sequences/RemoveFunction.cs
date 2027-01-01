namespace NetEvolve.Schemas.XPath.Functions.Sequences;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary><c>fn:remove</c> (Functions and Operators 1.0, 15.1.3): the target without the item at the position; a position outside the sequence removes nothing.</summary>
internal sealed class RemoveFunction : SequenceFunction
{
    /// <summary>Initializes a new instance of the <see cref="RemoveFunction"/> class.</summary>
    /// <param name="xpath4"><see langword="true"/> for the XPath 4.0 function, which takes a sequence of positions and removes the item at each one.</param>
    public RemoveFunction(bool xpath4 = false)
        : base("remove", 2, 2, [Items, xpath4 ? Integers : OneInteger]) => _xpath4 = xpath4;

    private readonly bool _xpath4;

    /// <inheritdoc />
    /// <remarks>The masks must not overlap, and the function of XPath 4.0 is registered first.</remarks>
    public override XPathVersionMask Versions =>
        _xpath4 ? XPathVersionMask.V40 : XPathVersionMask.All & ~XPathVersionMask.V40;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var target = invocation.Arguments[0];
        var count = target.Count;
        if (_xpath4)
        {
            return RemoveAll(ref invocation, target);
        }

        var position = invocation.Arguments[1][0].GetSaturatedInteger();
        if (position < 1 || position > count)
        {
            invocation.Result = target;
            return XPathEvaluationStatus.Ok;
        }

        var result = default(XdmItemList);
        try
        {
            for (var i = 0; i < count; i++)
            {
                if (i != position - 1)
                {
                    result.Add(target[i]);
                }
            }

            invocation.Result = result.ToSequence();
        }
        finally
        {
            result.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }

    // XPath 4.0: a position outside the sequence removes nothing, and a position that repeats is the same position.
    private static XPathEvaluationStatus RemoveAll(ref XPathFunctionCall invocation, in XdmSequence target)
    {
        var positions = invocation.Arguments[1];
        var count = target.Count;
        var removed = new bool[count];
        var any = false;
        for (var i = 0; i < positions.Count; i++)
        {
            var position = positions[i].GetSaturatedInteger();
            if (position >= 1 && position <= count)
            {
                removed[position - 1] = true;
                any = true;
            }
        }

        if (!any)
        {
            invocation.Result = target;
            return XPathEvaluationStatus.Ok;
        }

        var result = default(XdmItemList);
        try
        {
            for (var i = 0; i < count; i++)
            {
                if (!removed[i])
                {
                    result.Add(target[i]);
                }
            }

            invocation.Result = result.ToSequence();
        }
        finally
        {
            result.Dispose();
        }

        return XPathEvaluationStatus.Ok;
    }
}
