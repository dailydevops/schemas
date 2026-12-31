namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:has-children</c> (Functions and Operators 3.1, 14.1.4): whether the node has at least one child; false for the empty sequence. Without an argument it tests the context item.
/// Under XPath 4.0 the node is a generic node: a JNode has children when its value is an array with a member, a map with an entry, or a sequence of two or more items.
/// </summary>
internal sealed class HasChildrenFunction : Delta3Function
{
    private readonly bool _generic;

    /// <summary>Initializes a new instance of the <see cref="HasChildrenFunction"/> class.</summary>
    /// <param name="generic"><see langword="true"/> for the XPath 4.0 form, which takes XNodes and JNodes.</param>
    public HasChildrenFunction(bool generic = false)
        : base(
            "has-children",
            0,
            1,
            [generic ? new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne) : OptionalNode]
        ) => _generic = generic;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _generic ? XPathVersionMask.V40 : base.Versions;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (_generic && TryGetJNode(ref invocation, 0, out var jnode))
        {
            using var children = jnode.Children().GetEnumerator();
            invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(children.MoveNext()));
            return XPathEvaluationStatus.Ok;
        }

        var has = TryGetNode(ref invocation, 0, out var node, generalized: true) && !node.FirstChild().IsEmpty();
        invocation.Result = XdmSequence.Create(XdmItem.FromBoolean(has));
        return XPathEvaluationStatus.Ok;
    }
}
