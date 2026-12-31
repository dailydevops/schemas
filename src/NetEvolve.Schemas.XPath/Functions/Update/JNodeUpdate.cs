namespace NetEvolve.Schemas.XPath.Functions.Update;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The map and array side of <c>fn:update</c>. Only the selected nodes and their ancestors are rebuilt, the deepest first, without
/// recursion; every other value is retained as it is.
/// </summary>
internal sealed class JNodeUpdate
{
    private readonly XPathEvaluationContext _context;
    private readonly UpdateActions _actions;
    private readonly Dictionary<XPathJNode, List<XdmJNode>> _replaced = [];
    private readonly HashSet<XPathJNode> _selected = [];

    internal JNodeUpdate(XPathEvaluationContext context, UpdateActions actions)
    {
        _context = context;
        _actions = actions;
    }

    internal XdmJNode Run(XdmJNode origin, XdmSequence selected)
    {
        var levels = Validate(origin, selected);
        for (var depth = levels.Count - 1; depth >= 0; depth--)
        {
            foreach (var node in levels[depth])
            {
                var constructed = Construct(node);
                _replaced[new XPathJNode(node)] = _selected.Contains(new XPathJNode(node))
                    ? Apply(node, constructed)
                    : [constructed];
            }
        }

        return Construct(origin);
    }

    // The nodes to rebuild, by their distance to the origin node.
    private List<List<XdmJNode>> Validate(XdmJNode origin, XdmSequence selected)
    {
        var levels = new List<List<XdmJNode>>();
        var seen = new HashSet<XPathJNode>();
        var path = new List<XdmJNode>();
        for (var i = 0; i < selected.Count; i++)
        {
            if (!selected[i].TryGetJNode(out var item))
            {
                throw XPathErrors.Exception(
                    selected[i].TryGetNode(out _) ? XPathErrorCodes.FOUP0003 : XPathErrorCodes.XPTY0004
                );
            }

            path.Clear();
            var node = item.Node;
            while (!node.IsSameNode(origin))
            {
                if (node.Parent is null || node.IsItemAxisChild)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOUP0003);
                }

                path.Add(node);
                node = node.Parent;
            }

            if (path.Count == 0)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOUP0003);
            }

            _ = _selected.Add(item);
            for (var level = 0; level < path.Count; level++)
            {
                var step = path[path.Count - 1 - level];
                if (!seen.Add(new XPathJNode(step)))
                {
                    continue;
                }

                _context.Charge(1);
                if (level == levels.Count)
                {
                    levels.Add([]);
                }

                levels[level].Add(step);
            }
        }

        return levels;
    }

    // The node C of the specification: a new root with the key of the node and a value built from its new children.
    private XdmJNode Construct(XdmJNode node)
    {
        var kind = node.Kind;
        if (kind == XPathJNodeKind.Leaf)
        {
            return XdmJNode.CreateRoot(node.Value, node.Key);
        }

        var map = XdmMap.Empty;
        var members = new List<XdmSequence>();
        foreach (var child in node.Children())
        {
            _context.Charge(1);
            if (!_replaced.TryGetValue(new XPathJNode(child), out var parts))
            {
                parts = [child];
            }

            foreach (var part in parts)
            {
                if (kind != XPathJNodeKind.Map)
                {
                    members.Add(part.Value);
                    continue;
                }

                if (part.Key is not { } key || map.TryGetEntry(key, out _))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
                }

                map = map.Put(key, part.Value);
            }
        }

        _context.Limits.ThrowIfSequenceTooLarge(members.Count, default);
        var value = kind switch
        {
            XPathJNodeKind.Map => map.ToSequence(),
            XPathJNodeKind.Array => XdmSequence.Create(XdmItem.FromFunction(XdmArray.Create([.. members]))),
            _ => Concatenate(members),
        };
        return XdmJNode.CreateRoot(value, node.Key);
    }

    private XdmSequence Concatenate(List<XdmSequence> parts)
    {
        var items = new List<XdmItem>(parts.Count);
        foreach (var part in parts)
        {
            _context.Limits.ThrowIfSequenceTooLarge(items.Count + part.Count, default);
            for (var i = 0; i < part.Count; i++)
            {
                items.Add(part[i]);
            }
        }

        return XdmSequence.FromOwnedArray([.. items]);
    }

    // The nodes that take the place of a selected node.
    private List<XdmJNode> Apply(XdmJNode node, XdmJNode constructed)
    {
        var operands = _actions.Evaluate(XdmItem.FromJNode(new XPathJNode(constructed)), _context);
        var parent = node.Parent!.Kind;
        var result = new List<XdmJNode>();
        Add(result, operands.InsertBefore, parent);
        if (operands.Replace is { } replacement)
        {
            Add(result, replacement, parent);
        }
        else if (!operands.Delete)
        {
            var key = constructed.Key;
            if (operands.Rename is { } rename)
            {
                if (
                    rename.Count != 1
                    || rename[0].TryGetFunction(out _)
                    || rename[0].TryGetNode(out _)
                    || rename[0].TryGetJNode(out _)
                )
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                key = parent == XPathJNodeKind.Map ? rename[0] : throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
            }

            result.Add(XdmJNode.CreateRoot(operands.ReplaceValue ?? constructed.Value, key));
        }

        Add(result, operands.InsertAfter, parent);
        return result;
    }

    // A contributed node has to be a child of a parent of the same kind; a parentless node fits everywhere.
    private static void Add(List<XdmJNode> result, List<XdmItem> contributed, XPathJNodeKind parent)
    {
        for (var i = 0; i < contributed.Count; i++)
        {
            if (!contributed[i].TryGetJNode(out var item))
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
            }

            var node = item.Node;
            var fits =
                node.Parent is not { } own
                || parent switch
                {
                    XPathJNodeKind.Map => own.Kind == XPathJNodeKind.Map,
                    XPathJNodeKind.Array => own.Kind == XPathJNodeKind.Array,
                    _ => own.Kind != XPathJNodeKind.Map,
                };
            result.Add(fits ? node : throw XPathErrors.Exception(XPathErrorCodes.FOUP0004));
        }
    }
}
