namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>xsl:copy</c>: copies the context item (XSLT 2.0 section 11.9.1), or the item of the <see langword="select"/> expression (XSLT 3.0). Without
/// <see langword="select"/> and without a context item it is the dynamic error XPDY0002. A JNode, which only <c>xslt4</c> has, is copied as the XSLT 4.0 draft says (#2916).
/// </summary>
internal sealed class XsltCopyExecutable : XsltExecutable, IXsltSlotReader, IXsltLocalSlots
{
    private readonly XsltBodyExecutable _body;
    private readonly DocumentLocation _location;
    private readonly XsltExecutable? _attributeSets;
    private readonly bool _copyNamespaces;
    private readonly bool _inheritNamespaces;
    private readonly int[] _slots;
    private readonly QueryExpression? _select;

    internal XsltCopyExecutable(
        XsltBodyExecutable body,
        DocumentLocation location,
        int slotEnd,
        XsltExecutable? attributeSets = null,
        bool copyNamespaces = true,
        bool inheritNamespaces = true,
        QueryExpression? select = null
    )
    {
        ArgumentNullException.ThrowIfNull(body);

        _body = body;
        _location = location;
        _attributeSets = attributeSets;
        _copyNamespaces = copyNamespaces;
        _inheritNamespaces = inheritNamespaces;
        SlotEnd = slotEnd;
        _select = select;
        var slots = new SlotSet().Add(body).Add(attributeSets);
        if (select is not null)
        {
            _ = slots.Add(select);
        }

        _slots = slots.ToArray();
    }

    /// <inheritdoc />
    public ReadOnlySpan<int> ReferencedSlots => _slots;

    /// <inheritdoc />
    public int SlotEnd { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return _select is null ? CopyContextItem(frame, sink) : CopySelected(frame, sink, _select);
    }

    // The selected item is the singleton focus of the copy; the empty sequence is copied to nothing without running the content.
    private QueryStatus CopySelected(XsltFrame frame, ISequenceSink sink, QueryExpression select)
    {
        using var items = new ItemBuffer(frame.MaxSequenceLength);
        if (frame.Run.TryEvaluate(select, frame.Focus, items) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (items.Count > 1 || items.Overflow)
        {
            return ConstructionOutput.Error(
                frame,
                _location,
                "XTTE3180",
                "The select of xsl:copy gave more than one item."
            );
        }

        if (items.Count == 0)
        {
            return QueryStatus.Ok;
        }

        var outer = frame.Focus;
        var item = items.Get(0);
        frame.Focus = QueryFocus.ForItem(in item, 1, 1, items);
        try
        {
            return CopyContextItem(frame, sink);
        }
        finally
        {
            frame.Focus = outer;
        }
    }

    private QueryStatus CopyContextItem(XsltFrame frame, ISequenceSink sink)
    {
        var item = frame.Focus.Item;
        if (item.Kind == XdmItemKind.None)
        {
            return ConstructionOutput.Error(frame, _location, "XPDY0002", "The context item of xsl:copy is absent.");
        }

        if (item.TryGetJNode(out var jnode))
        {
            return CopyJNode(frame, sink, jnode.Node);
        }

        if (!item.TryGetNode(out var node))
        {
            sink.Item(in item);
            return ConstructionOutput.Surface(frame, sink, _location);
        }

        return node.Node.Kind switch
        {
            XmlNodeKind.Element => CopyElement(frame, sink, node),
            XmlNodeKind.Document => ElementConstruction.ConstructDocument(frame, sink, _location, _body),
            _ => ConstructionOutput.PushCopy(frame, sink, in item, _location),
        };
    }

    // XSLT 4.0 draft, "Shallow Copy: JNodes": the copy is a root that keeps the key. The content builds the array or the map of the
    // copy; the value of a leaf is taken as it is and the content is ignored.
    private QueryStatus CopyJNode(XsltFrame frame, ISequenceSink sink, XdmJNode source)
    {
        var value = source.Value;
        switch (source.Kind)
        {
            case XPathJNodeKind.Sequence:
                // The draft applies xsl:copy to each item, which ignores the content for the items that are no JNode, so its own
                // example cannot work; no JSON input has such a value.
                return frame.Fail(
                    new SchematronProblem(
                        SchematronDiagnosticCodes.XsltUnsupported,
                        "xsl:copy of a JNode whose value is a sequence of two or more items is not supported.",
                        _location
                    )
                );
            case XPathJNodeKind.Array:
            case XPathJNodeKind.Map:
                if (!ConstructionOutput.TryBeginTree(frame, sink, _location, out var probe))
                {
                    return QueryStatus.Problem;
                }

                var content = new ItemSequenceSink(probe.Names);
                _ = sink.EndTree(probe);
                if (_body.TryExecute(frame, content) == QueryStatus.Problem)
                {
                    return QueryStatus.Problem;
                }

                if (source.Kind == XPathJNodeKind.Array)
                {
                    value = XdmSequence.Create([ToArray(content.Result)]);
                }
                else if (TryMerge(content.Result, out var map))
                {
                    value = XdmSequence.Create([XdmItem.FromFunction(map)]);
                }
                else
                {
                    return ConstructionOutput.Error(
                        frame,
                        _location,
                        "XTTE3375",
                        "The content of xsl:copy of a map JNode must produce maps and JNodes with a key only."
                    );
                }

                break;
            default:
                break;
        }

        sink.Item(XdmItem.FromJNode(new XPathJNode(XdmJNode.CreateRoot(in value, source.Key))));
        return ConstructionOutput.Surface(frame, sink, _location);
    }

    // As xsl:array with select: a JNode gives its value as one member, another item is a member of its own.
    private static XdmItem ToArray(in XdmSequence content)
    {
        var members = new XdmSequence[content.Count];
        for (var i = 0; i < members.Length; i++)
        {
            var item = content[i];
            members[i] = item.TryGetJNode(out var jnode) ? jnode.Value : XdmSequence.Create([item]);
        }

        return XdmArray.Create(members).ToItem();
    }

    // The last of two entries with the same key wins. A JNode with a key is the entry of that key and its value: the draft says
    // "a JNode whose value is a map", but its own shallow-copy examples need the entry, or no map with an atomic value could be copied.
    // A JNode without a key (a root) and a map item give their entries.
    private static bool TryMerge(in XdmSequence content, out XdmMap merged)
    {
        merged = XdmMap.Empty;
        for (var i = 0; i < content.Count; i++)
        {
            var item = content[i];
            if (item.TryGetJNode(out var jnode))
            {
                if (jnode.Key is { } key)
                {
                    merged = merged.Put(key, jnode.Value);
                    continue;
                }

                if (jnode.Value.Count != 1)
                {
                    return false;
                }

                item = jnode.Value[0];
            }

            if (!item.TryGetFunction(out var function) || function is not XdmMap map)
            {
                return false;
            }

            foreach (var entry in map.Entries())
            {
                merged = merged.Put(entry.Key, entry.Value);
            }
        }

        return true;
    }

    // The new element has the name and the namespace nodes of the source; its attributes and children come from the content.
    private QueryStatus CopyElement(XsltFrame frame, ISequenceSink sink, XPathNode source)
    {
        var xml = source.Node;
        var names = source.Tree!.Names;
        var name = xml.Name;
        var namespaces = new List<NamespaceBinding>();
        // copy-namespaces="no": the namespace fixup declares what the name of the copy needs.
        for (var ns = _copyNamespaces ? xml.FirstNamespace : default; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            namespaces.Add(new NamespaceBinding(names.GetString(ns.Name.Local), ns.StringValue));
        }

        return ElementConstruction.Construct(
            frame,
            sink,
            _location,
            new ExpandedName(
                names.GetString(name.Prefix),
                names.GetString(name.Local),
                names.GetString(name.NamespaceUri)
            ),
            namespaces.ToArray(),
            [],
            _body,
            _attributeSets,
            _inheritNamespaces
        );
    }
}
