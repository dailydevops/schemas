namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Construction;

using System;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Where the construction instructions write: into the content of an element or document (a <see cref="ContentWriter"/>), into the
/// tree of another tree sink, or into a temporary tree of their own that an item sink returns as a node (design #150 EP-8). Nodes are
/// built only through the tree events of the sink and copied only through the Xml pump.
/// </summary>
/// <remarks>
/// An element, comment, processing instruction, attribute, or namespace node that an item sink returns is parentless: it is the root of
/// its own tree (a fragment of the Xml tree builder), as XSLT 2.0 requires; only the nodes that an <c>xsl:document</c> or a copy of a
/// document node returns have a document node. A sink that has no tree (the text of a message) gets the unsupported construct error for
/// any node that needs one.
/// </remarks>
internal static class ConstructionOutput
{
    /// <summary>Reports a dynamic error of an instruction: NES3301 with the code of the rule in the constraint.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="constraint">The code of the XSLT rule, such as <c>XTDE0820</c>.</param>
    /// <param name="message">The message.</param>
    /// <returns><see cref="QueryStatus.Problem"/>.</returns>
    internal static QueryStatus Error(XsltFrame frame, in DocumentLocation location, string constraint, string message)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(constraint);
        ArgumentNullException.ThrowIfNull(message);

        return frame.Fail(
            new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, message, location, constraint)
        );
    }

    /// <summary>Reports a construct that the sink cannot take as the unsupported XSLT construct error.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="message">The message.</param>
    /// <returns><see cref="QueryStatus.Problem"/>.</returns>
    internal static QueryStatus Unsupported(XsltFrame frame, in DocumentLocation location, string message)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(message);

        return frame.Fail(new SchematronProblem(SchematronDiagnosticCodes.XsltUnsupported, message, location));
    }

    /// <summary>Interns a name part in the table of the tree under construction.</summary>
    /// <param name="names">The table.</param>
    /// <param name="text">The text.</param>
    /// <param name="symbol">The handle when the result is <see langword="true"/>.</param>
    /// <param name="problem">The problem, without a location, when the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> when the table is frozen or full.</returns>
    internal static bool TryIntern(XmlNameTable names, string text, out XmlSymbol symbol, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(text);

        var status = names.TryIntern(text.AsSpan(), out symbol);
        if (status == XmlNameTableStatus.Ok)
        {
            problem = default;
            return true;
        }

        problem =
            status == XmlNameTableStatus.Frozen
                ? new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationFailed,
                    $"The name table of the temporary tree is frozen and does not contain '{text}'.",
                    default
                )
                : new SchematronProblem(
                    SchematronDiagnosticCodes.EvaluationLimitStop,
                    "The temporary tree exceeds the maximum number of distinct names.",
                    default
                );
        return false;
    }

    /// <summary>Copies a node and its descendants into a tree; a document node contributes its children.</summary>
    /// <param name="node">The node.</param>
    /// <param name="target">The events of the tree.</param>
    /// <param name="inheritNamespaces"><see langword="false"/> when the copied elements do not inherit the namespace nodes of the element they are added to (<c>inherit-namespaces="no"</c> of the parent).</param>
    /// <param name="copyNamespaces"><see langword="false"/> when the copied elements do not keep the namespace nodes of their source (<c>copy-namespaces="no"</c>).</param>
    internal static void Pump(XmlNode node, IXmlSink target, bool inheritNamespaces = true, bool copyNamespaces = true)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (
            !inheritNamespaces
            || !copyNamespaces
            || (node.Kind == XmlNodeKind.Element && node.Name.NamespaceUri.IsEmpty)
        )
        {
            target = new NamespaceControlSink(target, inheritNamespaces, copyNamespaces);
        }

        if (node.Kind != XmlNodeKind.Document)
        {
            XmlTreePump.Pump(node, target);
            return;
        }

        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            XmlTreePump.Pump(child, target);
        }
    }

    /// <summary>Gets the tree that a construction writes into: the tree of a tree sink, or a new temporary tree of an item sink.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="target">The events of the tree when the result is <see langword="true"/>.</param>
    /// <param name="scope">The namespace bindings in scope at the place in the tree.</param>
    /// <param name="owned">The temporary tree that the caller must end with <see cref="Complete"/>, or <see langword="null"/> when the sink owns the tree.</param>
    /// <returns><see langword="false"/> when the sink has no tree and the problem was recorded.</returns>
    internal static bool TryOpen(
        XsltFrame frame,
        ISequenceSink sink,
        in DocumentLocation location,
        out IXmlSink target,
        out NamespaceScope scope,
        out IXmlSink? owned
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        scope = NamespaceScope.Empty;
        owned = null;
        if (sink.Kind == SequenceSinkKind.Tree)
        {
            target = sink.Content;
            if (sink is ContentWriter writer)
            {
                scope = writer.ChildScope;
            }

            return true;
        }

        target = null!;
        if (!TryBeginTree(frame, sink, location, out var tree, true))
        {
            return false;
        }

        owned = tree;
        target = tree;
        return true;
    }

    /// <summary>Begins a temporary tree; a sink that has no tree answers with the unsupported construct error instead of an exception.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="tree">The events of the tree when the result is <see langword="true"/>.</param>
    /// <param name="fragment">Whether the tree has no document node, so its node is parentless.</param>
    /// <returns><see langword="false"/> when the problem was recorded.</returns>
    internal static bool TryBeginTree(
        XsltFrame frame,
        ISequenceSink sink,
        in DocumentLocation location,
        out IXmlSink tree,
        bool fragment = false
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        tree = null!;
        if (sink.Kind != SequenceSinkKind.Text)
        {
            try
            {
                tree = fragment ? FragmentSinks.Begin(sink) : sink.BeginTree();
                return true;
            }
            catch (InvalidOperationException)
            {
                // A sink of another kind may forward to a text sink, as the join sink of xsl:value-of does (#821).
            }
        }

        _ = Unsupported(
            frame,
            location,
            "A node cannot be constructed where only text is built (limitation); the sink has no tree."
        );
        return false;
    }

    /// <summary>Creates an item sink on the name table of the run, found through a temporary tree of the output sink.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The output sink.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="items">The item sink when the result is <see langword="true"/>.</param>
    /// <returns><see langword="false"/> when the sink has no tree and the problem was recorded.</returns>
    internal static bool TryNewItems(
        XsltFrame frame,
        ISequenceSink sink,
        in DocumentLocation location,
        out ItemSequenceSink items
    )
    {
        items = null!;
        if (!TryBeginTree(frame, sink, location, out var probe))
        {
            return false;
        }

        items = new ItemSequenceSink(probe.Names);
        _ = sink.EndTree(probe);
        return true;
    }

    /// <summary>Ends a temporary tree and pushes the node that it holds.</summary>
    /// <param name="sink">The item sink that began the tree.</param>
    /// <param name="owned">The tree, or <see langword="null"/> when the sink owns the tree and there is nothing to do.</param>
    /// <param name="push">Whether to push the node, <see langword="false"/> after a failure that only releases the tree.</param>
    internal static void Complete(ISequenceSink sink, IXmlSink? owned, bool push)
    {
        ArgumentNullException.ThrowIfNull(sink);

        if (owned is null)
        {
            return;
        }

        var node = FragmentSinks.End(sink, owned);
        if (push)
        {
            sink.Item(in node);
        }
    }

    /// <summary>Reports the problem that a sink recorded, located at the instruction that wrote last.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink that received the push.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the sink recorded a problem, otherwise <see cref="QueryStatus.Ok"/>.</returns>
    internal static QueryStatus Surface(XsltFrame frame, ISequenceSink sink, in DocumentLocation location)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        var problem = sink switch
        {
            ContentWriter writer => writer.Problem,
            TreeContentSink tree => tree.Problem,
            _ => null,
        };
        return problem is { } found
            ? frame.Fail(new SchematronProblem(found.Code, found.Message, location, found.Constraint))
            : QueryStatus.Ok;
    }

    /// <summary>Pushes an attribute node as content.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="attribute">The attribute: name as requested and value.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns>The status.</returns>
    internal static QueryStatus PushAttribute(
        XsltFrame frame,
        ISequenceSink sink,
        in PendingAttribute attribute,
        in DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (sink is ContentWriter writer)
        {
            _ = writer.TryAddAttribute(attribute.Prefix, attribute.Local, attribute.Uri, attribute.Value);
            return Surface(frame, sink, location);
        }

        return sink.Kind == SequenceSinkKind.Items
            ? PushRootNode(
                frame,
                sink,
                XmlNodeKind.Attribute,
                attribute.Prefix,
                attribute.Local,
                attribute.Uri,
                attribute.Value,
                location
            )
            : NotElementContent(frame, sink, location, "An attribute node");
    }

    /// <summary>Pushes a namespace node as content.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="binding">The namespace node: prefix and URI.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns>The status.</returns>
    internal static QueryStatus PushNamespace(
        XsltFrame frame,
        ISequenceSink sink,
        in NamespaceBinding binding,
        in DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        if (sink is ContentWriter writer)
        {
            _ = writer.TryAddNamespace(binding.Prefix, binding.Uri);
            return Surface(frame, sink, location);
        }

        return sink.Kind == SequenceSinkKind.Items
            ? PushRootNode(
                frame,
                sink,
                XmlNodeKind.Namespace,
                binding.Prefix,
                string.Empty,
                binding.Uri,
                binding.Uri,
                location
            )
            : NotElementContent(frame, sink, location, "A namespace node");
    }

    /// <summary>Pushes a comment node.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="value">The text of the comment.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns>The status.</returns>
    internal static QueryStatus PushComment(
        XsltFrame frame,
        ISequenceSink sink,
        string value,
        in DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(value);

        if (!TryOpen(frame, sink, location, out var target, out _, out var owned))
        {
            return QueryStatus.Problem;
        }

        target.Comment(value.AsSpan());
        Complete(sink, owned, true);
        return QueryStatus.Ok;
    }

    /// <summary>Pushes a processing instruction node.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="name">The target of the instruction.</param>
    /// <param name="value">The data of the instruction.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <returns>The status.</returns>
    internal static QueryStatus PushProcessingInstruction(
        XsltFrame frame,
        ISequenceSink sink,
        string name,
        string value,
        in DocumentLocation location
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(value);

        if (!TryOpen(frame, sink, location, out var target, out _, out var owned))
        {
            return QueryStatus.Problem;
        }

        if (!TryIntern(target.Names, name, out var symbol, out var problem))
        {
            Complete(sink, owned, false);
            return frame.Fail(new SchematronProblem(problem.Code, problem.Message, location, problem.Constraint));
        }

        target.ProcessingInstruction(symbol, value.AsSpan());
        Complete(sink, owned, true);
        return QueryStatus.Ok;
    }

    /// <summary>Pushes a copy of a node: a tree sink copies it through the pump, an item sink gets a copy in a temporary tree.</summary>
    /// <param name="frame">The frame that records the problem.</param>
    /// <param name="sink">The sink of the instruction.</param>
    /// <param name="item">The node.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="copyNamespaces"><see langword="false"/> for <c>copy-namespaces="no"</c>: the copy of an element or document keeps no namespace nodes of its source.</param>
    /// <returns>The status.</returns>
    internal static QueryStatus PushCopy(
        XsltFrame frame,
        ISequenceSink sink,
        in XdmItem item,
        in DocumentLocation location,
        bool copyNamespaces = true
    )
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        _ = item.TryGetNode(out var node);
        var xml = node.Node;

        // A tree sink pumps the node itself; without the namespace nodes the copy is made first and the sink pumps the copy.
        if (
            sink.Kind != SequenceSinkKind.Items
            && (copyNamespaces || xml.Kind is not (XmlNodeKind.Element or XmlNodeKind.Document))
        )
        {
            sink.Item(in item);
            return Surface(frame, sink, location);
        }

        if (xml.Kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
        {
            var names = xml.Tree!.Names;
            var name = xml.Name;
            return xml.Kind == XmlNodeKind.Attribute
                ? PushRootNode(
                    frame,
                    sink,
                    XmlNodeKind.Attribute,
                    names.GetString(name.Prefix),
                    names.GetString(name.Local),
                    names.GetString(name.NamespaceUri),
                    xml.StringValue,
                    location
                )
                : PushRootNode(
                    frame,
                    sink,
                    XmlNodeKind.Namespace,
                    names.GetString(name.Local),
                    string.Empty,
                    xml.StringValue,
                    xml.StringValue,
                    location
                );
        }

        if (!TryBeginTree(frame, sink, location, out var tree, xml.Kind != XmlNodeKind.Document))
        {
            return QueryStatus.Problem;
        }

        Pump(xml, tree, true, copyNamespaces);
        if (xml.Kind == XmlNodeKind.Document)
        {
            sink.Item(sink.EndTree(tree));
            return Surface(frame, sink, location);
        }

        Complete(sink, tree, true);
        return sink.Kind == SequenceSinkKind.Items ? QueryStatus.Ok : Surface(frame, sink, location);
    }

    // An attribute or namespace node of an item sink is the only node of a tree without a document node. A namespace node has the
    // prefix as its name and the URI as its value.
    private static QueryStatus PushRootNode(
        XsltFrame frame,
        ISequenceSink sink,
        XmlNodeKind kind,
        string prefix,
        string local,
        string uri,
        string value,
        in DocumentLocation location
    )
    {
        // A sink without fragments (such as the recording sink of xsl:try) gives a tree with a document node, which holds no attribute.
        if (sink is not IFragmentSink)
        {
            return Unsupported(
                frame,
                location,
                "A parentless attribute or namespace node cannot be constructed here (limitation); the sink returns no parentless node."
            );
        }

        if (!TryBeginTree(frame, sink, location, out var tree, true))
        {
            return QueryStatus.Problem;
        }

        if (
            !TryIntern(tree.Names, prefix, out var prefixSymbol, out var problem)
            || !TryIntern(tree.Names, local, out var localSymbol, out problem)
            || !TryIntern(tree.Names, uri, out var uriSymbol, out problem)
        )
        {
            Complete(sink, tree, false);
            return frame.Fail(new SchematronProblem(problem.Code, problem.Message, location, problem.Constraint));
        }

        if (kind == XmlNodeKind.Attribute)
        {
            tree.Attribute(new XmlName(prefixSymbol, localSymbol, uriSymbol), value.AsSpan());
        }
        else
        {
            tree.NamespaceDeclaration(prefixSymbol, uriSymbol);
        }

        Complete(sink, tree, true);
        return QueryStatus.Ok;
    }

    // A tree sink that is not the content of an element is the content of a document.
    private static QueryStatus NotElementContent(
        XsltFrame frame,
        ISequenceSink sink,
        in DocumentLocation location,
        string what
    ) =>
        sink.Kind == SequenceSinkKind.Tree
            ? Error(frame, location, "XTDE0420", what + " cannot be content of a document node.")
            : Unsupported(
                frame,
                location,
                what + " cannot be constructed here (limitation); the sink returns no parentless node."
            );
}
