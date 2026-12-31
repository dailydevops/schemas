namespace NetEvolve.Schemas.XPath.Functions.Update;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Construction;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The XML side of <c>fn:update</c>. The selected nodes are processed in reverse document order, so the descendants of a node are
/// done before it, and no step recurses: the depth of the tree never reaches the stack.
/// </summary>
internal sealed class XNodeUpdate
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";

    private readonly XPathEvaluationContext _context;
    private readonly UpdateActions _actions;
    private readonly SpanInterningNameTable _names = new(100_000);

    // The nodes that take the place of each processed node, and the ancestors of the selected nodes.
    private readonly Dictionary<XmlNode, List<Replacement>> _replaced = [];
    private readonly HashSet<XmlNode> _ancestors = [];

    internal XNodeUpdate(XPathEvaluationContext context, UpdateActions actions)
    {
        _context = context;
        _actions = actions;
    }

    internal XmlNode Run(XmlNode origin, XdmSequence selected)
    {
        var nodes = Validate(origin, selected);
        if (nodes.Count == 0 && origin.Kind is XmlNodeKind.Document or XmlNodeKind.Element)
        {
            return Untouched(origin);
        }

        nodes.Sort(static (left, right) => right.CompareDocumentOrder(left));
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            _replaced[node] = Apply(node, Construct(node));
        }

        return Construct(origin);
    }

    // Nothing is selected: the copy keeps what the tree itself holds, the attribute types of a DTD among it.
    private XmlNode Untouched(XmlNode origin)
    {
        ChargeTree(origin);
        using var builder = new XmlTreeBuilder(_names, null, false) { BaseUriString = BaseUriOf(origin) };
        XmlTreePump.Pump(origin, builder);
        return new XmlNode(builder.Complete(), 0);
    }

    // The pump copies in one step, so the limits of the constructed tree are applied to the tree before it.
    private void ChargeTree(XmlNode origin)
    {
        var count = 0;
        for (var node = origin; !node.IsEmpty; node = IdIndex.Next(node, origin))
        {
            var nodes = 1;
            if (node.Kind == XmlNodeKind.Element)
            {
                for (var at = node.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
                {
                    nodes++;
                }
            }

            count += nodes;
            if (count > _context.Limits.MaxSequenceSize)
            {
                throw XPathLimitErrors.SequenceSize(_context.Limits.MaxSequenceSize, default);
            }

            _context.Charge(nodes);
        }
    }

    private List<XmlNode> Validate(XmlNode origin, XdmSequence selected)
    {
        var nodes = new List<XmlNode>(selected.Count);
        var seen = new HashSet<XmlNode>();
        for (var i = 0; i < selected.Count; i++)
        {
            if (!selected[i].TryGetNode(out var item))
            {
                throw XPathErrors.Exception(
                    selected[i].TryGetJNode(out _) ? XPathErrorCodes.FOUP0003 : XPathErrorCodes.XPTY0004
                );
            }

            var node = item.Node;
            if (node == origin || node.Kind == XmlNodeKind.Namespace)
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOUP0003);
            }

            var parent = node.Parent;
            while (parent != origin)
            {
                if (parent.IsEmpty)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.FOUP0003);
                }

                parent = parent.Parent;
            }

            if (seen.Add(node))
            {
                _context.Charge(1);
                nodes.Add(node);
                for (var up = node.Parent; up != origin && _ancestors.Add(up); up = up.Parent) { }
            }
        }

        return nodes;
    }

    private NodeConstructionSink CreateSink() =>
        new(_names, NodeConstructionOptions.Default, _context, _context.Limits.MaxSequenceSize)
        {
            CopiesOwnNamespacesOnly = true,
            MarkXmlId = true,
        };

    // The base URI of the tree of C has to make base-uri(C) equal base-uri(N): a relative xml:base on N itself resolves again, so
    // the base of its parent applies then.
    private static string? BaseUriOf(XmlNode node)
    {
        if (node.Kind == XmlNodeKind.Element)
        {
            for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
            {
                if (
                    attribute.Tree!.Names.GetString(attribute.Name.Local) == "base"
                    && !attribute.Name.NamespaceUri.IsEmpty
                    && attribute.Tree.Names.GetString(attribute.Name.NamespaceUri) == XmlNamespace
                )
                {
                    return node.Parent.IsEmpty ? null : node.Parent.BaseUri?.OriginalString;
                }
            }
        }

        return node.BaseUri?.OriginalString;
    }

    // The node C of the specification: a parentless copy whose attributes and children are processed already.
    private XmlNode Construct(XmlNode node)
    {
        using var sink = CreateSink();
        if (node.Kind is XmlNodeKind.Document or XmlNodeKind.Element or XmlNodeKind.ProcessingInstruction)
        {
            sink.BaseUri = BaseUriOf(node);
        }

        switch (node.Kind)
        {
            case XmlNodeKind.Document:
                sink.StartDocument();
                Content(sink, node);
                sink.EndDocument();
                break;
            case XmlNodeKind.Element:
                Open(sink, node);
                Content(sink, node);
                sink.EndElement();
                break;
            case XmlNodeKind.Namespace:
                sink.NamespaceNode(
                    node.Name.Local.IsEmpty ? string.Empty : node.Tree!.Names.GetString(node.Name.Local),
                    node.StringValue
                );
                break;
            default:
                sink.CopyNode(node);
                break;
        }

        return sink.Complete();
    }

    private static XmlName MapName(NodeConstructionSink sink, XmlNode node)
    {
        var names = node.Tree!.Names;
        var name = node.Name;
        return sink.Names.Intern(
            Text(names, name.Prefix).AsSpan(),
            Text(names, name.Local).AsSpan(),
            Text(names, name.NamespaceUri).AsSpan()
        );
    }

    private static string Text(XmlNameTable names, XmlSymbol symbol) =>
        symbol.IsEmpty ? string.Empty : names.GetString(symbol);

    // The start of an element of the origin tree: its namespaces and its processed attributes.
    private void Open(NodeConstructionSink sink, XmlNode element)
    {
        sink.StartElement(MapName(sink, element), element);
        for (var attribute = element.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            Emit(sink, attribute);
        }
    }

    // The new children of a document or an element.
    private void Content(NodeConstructionSink sink, XmlNode parent)
    {
        var node = parent.FirstChild;
        while (!node.IsEmpty)
        {
            if (_ancestors.Contains(node) && !_replaced.ContainsKey(node))
            {
                Open(sink, node);
                if (!node.FirstChild.IsEmpty)
                {
                    node = node.FirstChild;
                    continue;
                }

                sink.EndElement();
            }
            else
            {
                Emit(sink, node);
            }

            while (node.NextSibling.IsEmpty)
            {
                node = node.Parent;
                if (node == parent)
                {
                    return;
                }

                sink.EndElement();
            }

            node = node.NextSibling;
        }
    }

    private void Emit(NodeConstructionSink sink, XmlNode node)
    {
        if (!_replaced.TryGetValue(node, out var replacements))
        {
            sink.CopyNode(node);
            return;
        }

        for (var i = 0; i < replacements.Count; i++)
        {
            var replacement = replacements[i];
            if (replacement.Contributed)
            {
                // A contributed node sees the namespaces of its new parent as well as its own.
                sink.CopiesOwnNamespacesOnly = false;
                sink.CopyNode(replacement.Node);
                sink.CopiesOwnNamespacesOnly = true;
            }
            else if (replacement.Name is null && replacement.Value is null)
            {
                sink.CopyNode(replacement.Node);
            }
            else
            {
                Changed(sink, replacement);
            }
        }
    }

    // The node C with a new name, a new value, or both.
    private static void Changed(NodeConstructionSink sink, in Replacement replacement)
    {
        var node = replacement.Node;
        var name = replacement.Name is { } renamed
            ? sink.Names.Intern(
                (renamed.Prefix ?? string.Empty).AsSpan(),
                renamed.Name.LocalName.AsSpan(),
                (renamed.Name.NamespaceName ?? string.Empty).AsSpan()
            )
            : default;
        switch (node.Kind)
        {
            case XmlNodeKind.Element:
                sink.StartElement(replacement.Name is null ? MapName(sink, node) : name, node);
                for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
                {
                    sink.CopyNode(attribute);
                }

                if (replacement.Value is { } text)
                {
                    sink.Text(text);
                }
                else
                {
                    for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                    {
                        sink.CopyNode(child);
                    }
                }

                sink.EndElement();
                break;
            case XmlNodeKind.Attribute:
                var attributeName = replacement.Name is null ? MapName(sink, node) : name;
                var value = replacement.Value ?? node.StringValue;
                if (
                    sink.Names.GetString(attributeName.Local) == "id"
                    && !attributeName.NamespaceUri.IsEmpty
                    && sink.Names.GetString(attributeName.NamespaceUri) == XmlNamespace
                )
                {
                    // xml:id, as in a computed attribute constructor: the value is normalized like an ID.
                    value = string.Join(
                        " ",
                        value.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    );
                }

                sink.Attribute(attributeName, value);
                break;
            case XmlNodeKind.Text:
                sink.Text(replacement.Value!);
                break;
            case XmlNodeKind.Comment:
                sink.Comment(replacement.Value!);
                break;
            default:
                var content = replacement.Value ?? node.StringValue;
                sink.ProcessingInstructionValue(
                    replacement.Name?.Name.LocalName ?? Text(node.Tree!.Names, node.Name.Local),
                    content
                );

                break;
        }
    }

    // The nodes that take the place of a selected node.
    private List<Replacement> Apply(XmlNode node, XmlNode constructed)
    {
        var operands = _actions.Evaluate(XdmItem.FromNode(new XPathNode(constructed)), _context);
        var attribute = node.Kind == XmlNodeKind.Attribute;
        var result = new List<Replacement>();
        Add(result, operands.InsertBefore, attribute);
        if (operands.Replace is { } replacement)
        {
            Add(result, replacement, attribute);
        }
        else if (!operands.Delete)
        {
            result.Add(
                new Replacement(
                    constructed,
                    operands.Rename is { } rename ? NewName(node.Kind, rename) : null,
                    operands.ReplaceValue is { } value ? NewValue(value) : null
                )
            );
        }

        Add(result, operands.InsertAfter, attribute);
        return result;
    }

    private static void Add(List<Replacement> result, List<XdmItem> contributed, bool attribute)
    {
        for (var i = 0; i < contributed.Count; i++)
        {
            if (
                !contributed[i].TryGetNode(out var node)
                || node.Kind == XdmNodeKind.Namespace
                || (node.Kind == XdmNodeKind.Attribute) != attribute
            )
            {
                throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
            }

            result.Add(new Replacement(node.Node, null, null, contributed: true));
        }
    }

    private static XdmQName NewName(XmlNodeKind kind, XdmSequence operand)
    {
        if (operand.Count != 1 || !operand[0].TryGetQName(out var name))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var valid = kind switch
        {
            XmlNodeKind.Element or XmlNodeKind.Attribute => true,
            // The target "xml" is reserved in any letter case.
            XmlNodeKind.ProcessingInstruction => string.IsNullOrEmpty(name!.Name.NamespaceName)
                && !string.Equals(name.Name.LocalName, "xml", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
        return valid ? name! : throw XPathErrors.Exception(XPathErrorCodes.FOUP0004);
    }

    private string NewValue(XdmSequence operand)
    {
        var atoms = XPathAtomization.Atomize(operand, _context.Annotations);
        var parts = new string[atoms.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = StringFunction.OfAtomic(atoms[i]);
        }

        return string.Join(" ", parts);
    }

    private readonly struct Replacement
    {
        internal Replacement(XmlNode node, XdmQName? name, string? value, bool contributed = false)
        {
            Contributed = contributed;
            Node = node;
            Name = name;
            Value = value;
        }

        internal XmlNode Node { get; }

        internal bool Contributed { get; }

        internal XdmQName? Name { get; }

        internal string? Value { get; }
    }
}
