namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Ordering;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:innermost</c> and <c>fn:outermost</c> (Functions and Operators 3.1, 14.2.1 and 14.2.2): the nodes of the argument that have no
/// descendant, or no ancestor, in the argument, in document order and without duplicates.
/// </summary>
/// <remarks>
/// The specification defines both over the axes: an element is an ancestor of its attributes and namespace nodes. So
/// <c>outermost</c> drops an attribute whose element is in the argument, and <c>innermost</c> drops an element whose attribute is in
/// the argument. Under XPath 4.0 the argument holds generic nodes: the ancestors of a JNode are its parents (the origin of an item axis
/// node is its parent), the XNodes come before the JNodes in the result, and each model keeps its own document order (slice 5 of #3011).
/// </remarks>
internal sealed class NodeSelectionFunction : Delta3Function
{
    private readonly bool _outermost;
    private readonly bool _generic;

    /// <summary>Initializes a new instance of the <see cref="NodeSelectionFunction"/> class.</summary>
    /// <param name="outermost"><see langword="true"/> for <c>fn:outermost</c>, <see langword="false"/> for <c>fn:innermost</c>.</param>
    /// <param name="generic"><see langword="true"/> for the XPath 4.0 form, which takes XNodes and JNodes.</param>
    public NodeSelectionFunction(bool outermost, bool generic = false)
        : base(outermost ? "outermost" : "innermost", 1, 1, [generic ? Items : NodeItems])
    {
        _outermost = outermost;
        _generic = generic;
    }

    /// <inheritdoc />
    public override XPathVersionMask Versions => _generic ? XPathVersionMask.V40 : base.Versions;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        if (_generic)
        {
            var generic = new XdmItem[argument.Count];
            argument.CopyTo(generic);
            if (GNodeOrder.HasJNode(generic))
            {
                invocation.Result = Generic(generic);
                return XPathEvaluationStatus.Ok;
            }
        }

        var nodes = new XPathNode[argument.Count];
        for (var i = 0; i < nodes.Length; i++)
        {
            if (!argument[i].TryGetNode(out nodes[i]))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        Array.Sort(nodes, static (left, right) => left.CompareDocumentOrder(in right));
        var count = 0;
        for (var i = 0; i < nodes.Length; i++)
        {
            if (count == 0 || !nodes[count - 1].IsSameNode(in nodes[i]))
            {
                nodes[count++] = nodes[i];
            }
        }

        var selected = _outermost ? Outermost(nodes, count) : Innermost(nodes, count);
        var items = new XdmItem[selected.Count];
        for (var i = 0; i < items.Length; i++)
        {
            var node = selected[i];
            items[i] = XdmItem.FromNode(in node);
        }

        invocation.Result = XdmSequence.FromOwnedArray(items);
        return XPathEvaluationStatus.Ok;
    }

    // A call that holds a JNode: the XNodes and the JNodes are selected apart, as the two models share no ancestor.
    private XdmSequence Generic(XdmItem[] items)
    {
        for (var i = 0; i < items.Length; i++)
        {
            if (!items[i].IsGNode)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        var sorted = GNodeOrder.SortDistinct(items);
        var xnodes = new List<XPathNode>();
        var jnodes = new List<XPathJNode>();
        for (var i = 0; i < sorted.Count; i++)
        {
            if (sorted[i].TryGetNode(out var xnode))
            {
                xnodes.Add(xnode);
            }
            else if (sorted[i].TryGetJNode(out var jnode))
            {
                jnodes.Add(jnode);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        var xarray = xnodes.ToArray();
        var selectedX = _outermost ? Outermost(xarray, xarray.Length) : Innermost(xarray, xarray.Length);
        var selectedJ = _outermost ? OutermostJNodes(jnodes) : InnermostJNodes(jnodes);
        var result = new XdmItem[selectedX.Count + selectedJ.Count];
        for (var i = 0; i < selectedX.Count; i++)
        {
            var node = selectedX[i];
            result[i] = XdmItem.FromNode(in node);
        }

        for (var i = 0; i < selectedJ.Count; i++)
        {
            var node = selectedJ[i];
            result[selectedX.Count + i] = XdmItem.FromJNode(in node);
        }

        return XdmSequence.FromOwnedArray(result);
    }

    private static List<XPathJNode> OutermostJNodes(List<XPathJNode> nodes)
    {
        var all = new HashSet<XPathJNode>(nodes);
        var result = new List<XPathJNode>();
        for (var i = 0; i < nodes.Count; i++)
        {
            var covered = false;
            for (var parent = nodes[i].Parent; !covered && parent is { } ancestor; parent = ancestor.Parent)
            {
                covered = all.Contains(ancestor);
            }

            if (!covered)
            {
                result.Add(nodes[i]);
            }
        }

        return result;
    }

    private static List<XPathJNode> InnermostJNodes(List<XPathJNode> nodes)
    {
        // An ancestor is marked once; the walk stops at the first one that is marked, because the rest of the chain is marked too.
        var hasDescendant = new HashSet<XPathJNode>();
        for (var i = 0; i < nodes.Count; i++)
        {
            var parent = nodes[i].Parent;
            while (parent is { } ancestor && hasDescendant.Add(ancestor))
            {
                parent = ancestor.Parent;
            }
        }

        var result = new List<XPathJNode>();
        for (var i = 0; i < nodes.Count; i++)
        {
            if (!hasDescendant.Contains(nodes[i]))
            {
                result.Add(nodes[i]);
            }
        }

        return result;
    }

    private static List<XPathNode> Outermost(XPathNode[] nodes, int count)
    {
        var all = new HashSet<XPathNode>();
        for (var i = 0; i < count; i++)
        {
            _ = all.Add(nodes[i]);
        }

        var result = new List<XPathNode>();
        for (var i = 0; i < count; i++)
        {
            var covered = false;
            for (var parent = nodes[i].Parent(); !covered && !parent.IsEmpty(); parent = parent.Parent())
            {
                covered = all.Contains(parent);
            }

            if (!covered)
            {
                result.Add(nodes[i]);
            }
        }

        return result;
    }

    private static List<XPathNode> Innermost(XPathNode[] nodes, int count)
    {
        // An ancestor is marked once; the walk stops at the first one that is marked, because the rest of the chain is marked too.
        var hasDescendant = new HashSet<XPathNode>();
        for (var i = 0; i < count; i++)
        {
            var parent = nodes[i].Parent();
            while (!parent.IsEmpty() && hasDescendant.Add(parent))
            {
                parent = parent.Parent();
            }
        }

        var result = new List<XPathNode>();
        for (var i = 0; i < count; i++)
        {
            if (!hasDescendant.Contains(nodes[i]))
            {
                result.Add(nodes[i]);
            }
        }

        return result;
    }
}
