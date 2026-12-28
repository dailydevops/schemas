namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:siblings</c> (Functions and Operators 4.0): the children of the parent of a generic node in document order, the node itself
/// among them. A node that is no child of its parent (a root, an attribute, a namespace node, and a JNode reached by the <c>item</c>
/// axis) has no siblings, so the result is the node alone. The empty sequence gives the empty sequence; without an argument the
/// context item is the node (an empty context value gives the empty sequence; XPDY0002 when it is absent, XPTY0004 when it is no generic node).
/// </summary>
internal sealed class SiblingsFunction : Delta4Function
{
    /// <summary>Initializes a new instance of the <see cref="SiblingsFunction"/> class.</summary>
    public SiblingsFunction()
        : base("siblings", 0, 1, [new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrOne)]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        XdmItem item;
        if (invocation.Arguments.Length > 0)
        {
            var argument = invocation.Arguments[0];
            if (argument.IsEmpty)
            {
                return XPathEvaluationStatus.Ok;
            }

            item = argument[0];
        }
        else if (invocation.Context.ContextValueIsEmpty)
        {
            // XPath 4.0: an empty context value is the empty sequence, as an empty argument.
            return XPathEvaluationStatus.Ok;
        }
        else
        {
            item = invocation.Context.ContextItem ?? throw XPathErrors.Exception(XPathErrorCodes.XPDY0002);
        }

        var siblings = new List<XdmItem>();
        if (item.TryGetNode(out var node))
        {
            XNodeSiblings(node, siblings);
        }
        else if (item.TryGetJNode(out var jnode))
        {
            JNodeSiblings(jnode, siblings);
        }
        else
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        invocation.Context.Limits.ThrowIfSequenceTooLarge(siblings.Count, new SourceSpan(-1, 0));
        invocation.Result = XdmSequence.FromOwnedArray(siblings.ToArray());
        return XPathEvaluationStatus.Ok;
    }

    private static void XNodeSiblings(XPathNode node, List<XdmItem> siblings)
    {
        var parent = node.Parent();
        if (parent.IsEmpty() || node.Kind is XdmNodeKind.Attribute or XdmNodeKind.Namespace)
        {
            siblings.Add(XdmItem.FromNode(in node));
            return;
        }

        for (var child = parent.FirstChild(); !child.IsEmpty(); child = child.NextSibling())
        {
            siblings.Add(XdmItem.FromNode(in child));
        }
    }

    private static void JNodeSiblings(XPathJNode node, List<XdmItem> siblings)
    {
        if (node.Node.Parent is null || node.Node.IsItemAxisChild)
        {
            siblings.Add(XdmItem.FromJNode(in node));
            return;
        }

        foreach (var child in node.Parent!.Value.Children())
        {
            siblings.Add(XdmItem.FromJNode(in child));
        }
    }
}
