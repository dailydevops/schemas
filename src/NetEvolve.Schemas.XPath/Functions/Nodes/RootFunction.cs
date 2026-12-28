namespace NetEvolve.Schemas.XPath.Functions.Nodes;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:root</c>: the topmost ancestor of a node, of the context item without an argument, and the empty sequence for the empty sequence.
/// Under XPath 4.0 the node is a generic node: the root of a JNode is the parentless JNode of its tree (slice 5 of #3011).
/// </summary>
internal sealed class RootFunction : NodeFunction
{
    private readonly bool _generic;

    /// <summary>Initializes a new instance of the <see cref="RootFunction"/> class.</summary>
    /// <param name="generic"><see langword="true"/> for the XPath 4.0 form, which takes XNodes and JNodes.</param>
    public RootFunction(bool generic = false)
        : base(
            "root",
            0,
            1,
            [new XPathParameterType(generic ? XPathItemType.Item : XPathItemType.Node, Occurrence.ZeroOrOne)]
        ) => _generic = generic;

    /// <inheritdoc />
    public override XPathVersionMask Versions =>
        _generic ? XPathVersionMask.V40 : XPathVersionMask.V20 | XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        if (_generic && TryGetJNode(ref invocation, out var jnode))
        {
            invocation.Result = XdmSequence.Create(XdmItem.FromJNode(in jnode));
            return XPathEvaluationStatus.Ok;
        }

        if (TryGetNode(ref invocation, 0, out var node))
        {
            for (var parent = node.Parent(); !parent.IsEmpty(); parent = node.Parent())
            {
                node = parent;
            }

            invocation.Result = XdmSequence.Create(XdmItem.FromNode(in node));
        }

        return XPathEvaluationStatus.Ok;
    }

    // A JNode argument (or context item) gives its root; an XNode or the empty sequence is left to the XNode path, and any other item is XPTY0004.
    private static bool TryGetJNode(ref XPathFunctionCall invocation, out XPathJNode root)
    {
        XdmItem item;
        if (invocation.Arguments.Length > 0)
        {
            var argument = invocation.Arguments[0];
            if (argument.IsEmpty)
            {
                root = default;
                return false;
            }

            item = argument[0];
        }
        else if (invocation.Context.ContextValueIsEmpty)
        {
            // XPath 4.0: an empty context value is the empty sequence, as an empty argument; the XNode path returns it.
            root = default;
            return false;
        }
        else
        {
            item = invocation.Context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        }

        if (item.TryGetJNode(out var jnode))
        {
            var current = jnode;
            while (current.Parent is { } parent)
            {
                current = parent;
            }

            root = current;
            return true;
        }

        root = default;
        return item.IsNode ? false : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
