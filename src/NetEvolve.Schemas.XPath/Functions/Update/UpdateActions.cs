namespace NetEvolve.Schemas.XPath.Functions.Update;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The <c>$actions</c> map of one call of <c>fn:update</c>, checked as far as it can be before a node is selected.</summary>
internal sealed class UpdateActions
{
    private readonly XdmSequence? _delete;
    private readonly XdmSequence? _replace;
    private readonly XdmSequence? _replaceValue;
    private readonly XdmSequence? _rename;
    private readonly XdmSequence? _insertBefore;
    private readonly XdmSequence? _insertAfter;

    internal UpdateActions(in XdmSequence argument)
    {
        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var key = entries[i].Key;
            if (!key.TryGetString(out var name) && !key.TryGetUntypedAtomic(out name) && !key.TryGetAnyUri(out name))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            var operand = entries[i].Value;
            switch (name)
            {
                case "delete":
                    _delete = operand;
                    break;
                case "replace":
                    _replace = operand;
                    break;
                case "replace-value":
                    _replaceValue = operand;
                    break;
                case "rename":
                    _rename = operand;
                    break;
                case "insert-before":
                    _insertBefore = operand;
                    break;
                case "insert-after":
                    _insertAfter = operand;
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        var changes = _replaceValue is not null || _rename is not null;
        if (
            entries.Length == 0
            || (_delete is not null && _replace is not null)
            || ((_delete is not null || _replace is not null) && changes)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
        }
    }

    internal bool Renames => _rename is not null;

    // Every operand is determined with the same constructed node, before any of them is applied.
    internal UpdateOperands Evaluate(in XdmItem constructed, XPathEvaluationContext context)
    {
        var delete = Operand(_delete, constructed, context);
        if (delete is { IsEmpty: false })
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
        }

        return new UpdateOperands
        {
            Delete = delete is not null,
            InsertBefore = Contributed(Operand(_insertBefore, constructed, context), context),
            Replace = _replace is null ? null : Contributed(Operand(_replace, constructed, context), context),
            ReplaceValue = Operand(_replaceValue, constructed, context),
            Rename = Operand(_rename, constructed, context),
            InsertAfter = Contributed(Operand(_insertAfter, constructed, context), context),
        };
    }

    private static XdmSequence? Operand(XdmSequence? operand, in XdmItem constructed, XPathEvaluationContext context)
    {
        if (
            operand is not { Count: 1 } value
            || XdmArray.TryGet(value[0], out _)
            || XdmMap.TryRead(value, out _)
            || !value[0].TryGetFunction(out _)
        )
        {
            return operand;
        }

        return Callbacks.Call(Callbacks.Require(value, 1), context, [XdmSequence.Create(constructed)]);
    }

    // The nodes an operand contributes: a document node or a root JNode contributes its children, a map or an array the children of
    // its jtree root; any other node contributes itself.
    private static List<XdmItem> Contributed(XdmSequence? operand, XPathEvaluationContext context)
    {
        var nodes = new List<XdmItem>();
        if (operand is not { } items)
        {
            return nodes;
        }

        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.TryGetNode(out var node))
            {
                if (node.Kind != XdmNodeKind.Document)
                {
                    nodes.Add(item);
                    continue;
                }

                for (var child = node.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                {
                    nodes.Add(XdmItem.FromNode(new XPathNode(child)));
                }
            }
            else if (item.TryGetJNode(out var jnode))
            {
                if (jnode.Node.IsRoot && jnode.Node.Key is null)
                {
                    AddChildren(jnode.Node, nodes, context);
                }
                else
                {
                    nodes.Add(item);
                }
            }
            else if (XdmArray.TryGet(item, out _) || XdmMap.TryRead(XdmSequence.Create(item), out _))
            {
                AddChildren(XdmJNode.CreateRoot(XdmSequence.Create(item)), nodes, context);
            }
            else
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
            }
        }

        return nodes;
    }

    private static void AddChildren(XdmJNode root, List<XdmItem> nodes, XPathEvaluationContext context)
    {
        foreach (var child in root.Children())
        {
            context.Charge(1);
            nodes.Add(XdmItem.FromJNode(new XPathJNode(child)));
        }
    }
}
