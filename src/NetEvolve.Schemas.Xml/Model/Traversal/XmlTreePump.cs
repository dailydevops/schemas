namespace NetEvolve.Schemas.Xml.Model.Traversal;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Writer;

/// <summary>Pumps a document or an element subtree of the model into a sink.</summary>
/// <remarks>
/// <para>
/// Events follow the reader order for the same content. The traversal is iterative and keeps no stack, so the depth of a tree
/// is not limited; it allocates nothing per node when the sink shares the name table of the tree.
/// </para>
/// <para>
/// A subtree is self-contained: its root element declares every namespace in scope there, including those declared on
/// ancestors. Below the root, only declarations that change the in-scope bindings are emitted, followed by the undeclarations
/// (an empty URI) of prefixes that the parent has in scope; the source order of the declarations is not kept.
/// </para>
/// <para>
/// Limitations: the model does not keep the XML declaration, the origin of text (CDATA or reference) or redundant
/// redeclarations of an unchanged binding, so a pumped document carries an empty declaration, text events of kind
/// <see cref="XmlTextKind.Text"/> and none of those redeclarations.
/// </para>
/// <para>
/// A tree built with <c>PreserveDtdNodes</c> holds document type and entity reference nodes: the pump reports a document type node
/// as a <see cref="IXmlSink.Doctype"/> event, and an entity reference node as <see cref="IXmlEntityReferenceSink.StartEntityReference"/>
/// and <see cref="IXmlEntityReferenceSink.EndEntityReference"/> around the events of the expansion when the sink (of a reference type)
/// implements <see cref="IXmlEntityReferenceSink"/>; any other sink receives the expansion as plain content. Without such nodes the pumped
/// document carries no doctype event.
/// </para>
/// </remarks>
public static class XmlTreePump
{
    /// <summary>Pumps a node and its descendants into a class sink.</summary>
    /// <param name="node">
    /// The document, element, text, comment, processing instruction, document type or entity reference node. An attribute or namespace node emits nothing,
    /// because neither is an event of the sink contract on its own; they are pumped as part of their element.
    /// </param>
    /// <param name="sink">The sink.</param>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="default"/> or <paramref name="sink"/> is <see langword="null"/>.</exception>
    public static void Pump(XmlNode node, IXmlSink sink)
    {
        // The writer is sealed and implements only the sink contract: a struct sink forwarding to it gives the same events
        // without the interface dispatch per event.
        if (sink is XmlWriter writer)
        {
            var forward = new XmlWriterPumpSink(writer);
            Pump(node, ref forward);
            return;
        }

        Pump(node, ref sink);
    }

    /// <summary>Pumps a node and its descendants into a class sink or a mutable struct sink.</summary>
    /// <typeparam name="TSink">The sink type.</typeparam>
    /// <param name="node">
    /// The document, element, text, comment or processing instruction node. An attribute or namespace node emits nothing,
    /// because neither is an event of the sink contract on its own; they are pumped as part of their element.
    /// </param>
    /// <param name="sink">The sink, passed by reference so a struct sink keeps its state.</param>
    /// <exception cref="ArgumentNullException"><paramref name="node"/> is <see langword="default"/> or <paramref name="sink"/> is a <see langword="null"/> reference.</exception>
    public static void Pump<TSink>(XmlNode node, ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
        => Walk(node, ref sink, undeclarePrefixes: false);

    // Like Pump, but a prefix that the parent has in scope and the element has not is undeclared too, which only XML 1.1 allows.
    internal static void PumpUndeclaringPrefixes(XmlNode node, IXmlSink sink) =>
        Walk(node, ref sink, undeclarePrefixes: true);

    private static void Walk<TSink>(XmlNode node, ref TSink sink, bool undeclarePrefixes)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        ArgumentNullException.ThrowIfNull(node.Tree, nameof(node));

        // A struct sink cannot be null; skipping the check for it keeps the call from boxing.
        if (!typeof(TSink).IsValueType)
        {
#if NET9_0_OR_GREATER
            ArgumentNullException.ThrowIfNull(Unsafe.As<TSink, object?>(ref sink), nameof(sink));
#else
            ArgumentNullException.ThrowIfNull(sink);
#endif
        }

        // XmlTree can only be derived inside this assembly, and XmlDocumentTree is its only implementation.
        var tree = (XmlDocumentTree)node.Tree;
        var target = sink.Names;
        var root = node.Index;
        var index = root;
        var slot = -1;

        // Like the reader, offer the declaration facts to a class sink and to an XmlAttributeInfoStructSink<T> only.
        var info = XmlParser.FindInfoSink(ref sink);
        var entities = FindEntitySink(ref sink);
        while (true)
        {
            var kind = Open(tree, index, root, ref sink, target, ref slot, info, entities, undeclarePrefixes);
            var child = kind is XmlNodeKind.Document or XmlNodeKind.Element or XmlNodeKind.EntityReference
                ? tree.GetFirstInterchangeChild(index)
                : XmlTree.NoNode;
            if (child != XmlTree.NoNode)
            {
                index = child;
                continue;
            }

            while (true)
            {
                Close(tree, index, ref sink, target, entities);
                if (index == root)
                {
                    return;
                }

                var sibling = tree.GetNextInterchangeSibling(index);
                if (sibling != XmlTree.NoNode)
                {
                    index = sibling;
                    break;
                }

                index = tree.GetInterchangeParent(index);
            }
        }
    }

    private static XmlNodeKind Open<TSink>(
        XmlDocumentTree tree,
        int index,
        int root,
        ref TSink sink,
        XmlNameTable target,
        ref int slot,
        IXmlAttributeInfoSink? info,
        IXmlEntityReferenceSink? entities,
        bool undeclarePrefixes
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        var kind = tree.GetKind(index);
        switch (kind)
        {
            case XmlNodeKind.Document:
                sink.StartDocument(default);
                break;
            case XmlNodeKind.DocumentType:
                sink.Doctype(
                    new XmlDoctypeInfo(
                        tree.Names.GetString(tree.GetName(index).Local).AsSpan(),
                        tree.GetPublicId(index).AsSpan(),
                        tree.GetSystemId(index).AsSpan(),
                        tree.GetValueSpan(index)
                    )
                );
                break;
            case XmlNodeKind.EntityReference:
                entities?.StartEntityReference(Map(tree, tree.GetName(index).Local, target));
                break;
            case XmlNodeKind.Element:
                OpenElement(tree, index, root, ref sink, target, ref slot, info, undeclarePrefixes);
                break;
            case XmlNodeKind.Text:
                sink.Text(tree.GetValueSpan(index), XmlTextKind.Text);
                break;
            case XmlNodeKind.Comment:
                sink.Comment(tree.GetValueSpan(index));
                break;
            case XmlNodeKind.ProcessingInstruction:
                sink.ProcessingInstruction(Map(tree, tree.GetName(index).Local, target), tree.GetValueSpan(index));
                break;
            case XmlNodeKind.Attribute:
            case XmlNodeKind.Namespace:
            default:
                break;
        }

        return kind;
    }

    private static void Close<TSink>(
        XmlDocumentTree tree,
        int index,
        ref TSink sink,
        XmlNameTable target,
        IXmlEntityReferenceSink? entities
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        switch (tree.GetKind(index))
        {
            case XmlNodeKind.Document:
                sink.EndDocument();
                break;
            case XmlNodeKind.Element:
                sink.EndElement(Map(tree, tree.GetName(index), target));
                break;
            case XmlNodeKind.EntityReference:
                entities?.EndEntityReference(Map(tree, tree.GetName(index).Local, target));
                break;
            case XmlNodeKind.DocumentType:
            case XmlNodeKind.Attribute:
            case XmlNodeKind.Namespace:
            case XmlNodeKind.Text:
            case XmlNodeKind.Comment:
            case XmlNodeKind.ProcessingInstruction:
            default:
                break;
        }
    }

    private static void OpenElement<TSink>(
        XmlDocumentTree tree,
        int index,
        int root,
        ref TSink sink,
        XmlNameTable target,
        ref int slot,
        IXmlAttributeInfoSink? info,
        bool undeclarePrefixes
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        sink.StartElement(Map(tree, tree.GetName(index), target), tree.GetPositionForward(index, ref slot));

        // An element below the root that does not own a scope has the bindings of its parent, so it declares nothing.
        if (index != root && !tree.IsNamespaceOwner(index))
        {
            WriteAttributes(tree, index, ref sink, target, info);
            return;
        }

        // The root of a pump declares everything in scope; below it only changes against the parent are declared.
        var parent = index == root ? XmlTree.NoNode : tree.GetParent(index);
        if (parent != XmlTree.NoNode && tree.GetKind(parent) != XmlNodeKind.Element)
        {
            parent = XmlTree.NoNode;
        }

        // ponytail: quadratic in the number of in-scope bindings per element; index them if documents with hundreds of prefixes matter.
        for (var ns = tree.GetFirstNamespace(index); ns != XmlTree.NoNode; ns = tree.GetNextNamespace(ns))
        {
            var prefix = tree.GetName(ns).Local;
            var uri = tree.GetNamespaceUri(ns);
            if (parent == XmlTree.NoNode || !IsBound(tree, parent, prefix, uri))
            {
                sink.NamespaceDeclaration(Map(tree, prefix, target), Map(tree, uri, target));
            }
        }

        if (parent != XmlTree.NoNode)
        {
            // A default namespace in scope on the parent but not here was undeclared by an empty URI. XML 1.0 cannot
            // undeclare a prefix, so a prefixed binding simply stays in scope in the output unless the caller writes XML 1.1.
            for (var ns = tree.GetFirstNamespace(parent); ns != XmlTree.NoNode; ns = tree.GetNextNamespace(ns))
            {
                var prefix = tree.GetName(ns).Local;
                if ((prefix.IsEmpty || undeclarePrefixes) && !IsPrefixBound(tree, index, prefix))
                {
                    sink.NamespaceDeclaration(Map(tree, prefix, target), default);
                }
            }
        }

        WriteAttributes(tree, index, ref sink, target, info);
    }

    private static void WriteAttributes<TSink>(
        XmlDocumentTree tree,
        int index,
        ref TSink sink,
        XmlNameTable target,
        IXmlAttributeInfoSink? info
    )
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        for (var at = tree.GetFirstAttribute(index); at != XmlTree.NoNode; at = tree.GetNextAttribute(at))
        {
            var name = tree.GetName(at);
            sink.Attribute(Map(tree, name, target), tree.GetValueSpan(at));
            if (info is not null)
            {
                // The model keeps neither the position nor the normalization flag of an attribute, so they stay default.
                // A tree builder uses only the type and the flag, so it gets no name and value (they would be allocated for nothing).
                if (info is XmlTreeBuilder)
                {
                    info.AttributeInfo(
                        new ValidationAttributeInfo(
                            default,
                            default,
                            tree.GetAttributeType(at),
                            tree.GetIsSpecified(at),
                            default
                        )
                    );
                    continue;
                }

                var written = name.Prefix.IsEmpty
                    ? tree.Names.GetString(name.Local)
                    : tree.Names.GetString(name.Prefix) + ":" + tree.Names.GetString(name.Local);
                info.AttributeInfo(
                    new ValidationAttributeInfo(
                        written.AsMemory(),
                        tree.GetValueSpan(at).ToString().AsMemory(),
                        tree.GetAttributeType(at),
                        tree.GetIsSpecified(at),
                        default
                    )
                );
            }
        }

        sink.EndAttributes();
    }

    // Only a sink of a reference type is offered the entity reference events, like the declaration facts.
    private static IXmlEntityReferenceSink? FindEntitySink<TSink>(ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        if (typeof(TSink).IsValueType)
        {
            return null;
        }

#if NET9_0_OR_GREATER
        return Unsafe.As<TSink, object>(ref sink) as IXmlEntityReferenceSink;
#else
        return sink as IXmlEntityReferenceSink;
#endif
    }

    private static bool IsBound(XmlDocumentTree tree, int element, XmlSymbol prefix, XmlSymbol uri)
    {
        for (var ns = tree.GetFirstNamespace(element); ns != XmlTree.NoNode; ns = tree.GetNextNamespace(ns))
        {
            if (tree.GetName(ns).Local == prefix)
            {
                return tree.GetNamespaceUri(ns) == uri;
            }
        }

        return false;
    }

    private static bool IsPrefixBound(XmlDocumentTree tree, int element, XmlSymbol prefix)
    {
        for (var ns = tree.GetFirstNamespace(element); ns != XmlTree.NoNode; ns = tree.GetNextNamespace(ns))
        {
            if (tree.GetName(ns).Local == prefix)
            {
                return true;
            }
        }

        return false;
    }

    // Symbols are only valid for their own table: translate when the sink uses another one.
    private static XmlSymbol Map(XmlDocumentTree tree, XmlSymbol symbol, XmlNameTable target) =>
        symbol.IsEmpty || ReferenceEquals(tree.Names, target) ? symbol : target.Intern(tree.Names.GetString(symbol));

    private static XmlName Map(XmlDocumentTree tree, XmlName name, XmlNameTable target) =>
        ReferenceEquals(tree.Names, target)
            ? name
            : new XmlName(
                Map(tree, name.Prefix, target),
                Map(tree, name.Local, target),
                Map(tree, name.NamespaceUri, target)
            );
}
