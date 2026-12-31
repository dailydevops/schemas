namespace NetEvolve.Schemas.XQuery.Construction.Core;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The construction sink of XQuery 1.0: it creates one new tree on <see cref="XmlTreeBuilder"/> from a sequence of calls and
/// applies the content rules of section 3.7.1.3. A constructor evaluator pushes its content in order and reads the node with
/// <see cref="Complete"/>.
/// </summary>
/// <remarks>
/// <para>
/// Content rules: adjacent atomic values are separated by one space (a text, a comment, a processing instruction, an element,
/// or a copied node restarts the adjacency), adjacent text is merged, empty text is dropped, a copied document node is replaced
/// by its children, and attributes must come before any other content (<c>XQTY0024</c>, <c>XQDY0025</c>). An element start is
/// held back until its first content or its end so that the attributes it gets can take part in the namespace fix-up (section
/// 3.7.4): the namespaces that its name and its attribute names need are declared, and a prefix that clashes is replaced by a
/// generated one for an attribute.
/// </para>
/// <para>
/// Elements and attributes carry the annotations <c>xs:untyped</c> and <c>xs:untypedAtomic</c> because the tree of the Xml
/// package has no type information. Trees order among each other by creation (<see cref="XmlTree.TreeId"/>), which the tree gets
/// when <see cref="Complete"/> finishes it. Not thread-safe; one instance per constructed tree.
/// </para>
/// </remarks>
internal sealed class XQueryConstructionSink : IDisposable
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

    private struct Frame
    {
        internal bool IsDocument;
        internal bool Pending;
        internal bool HasContent;
        internal bool Inherit;
        internal XmlName Name;
        internal CopiedAnnotationMap.Snapshot? Copied;
        internal int ScopeMark;
        internal int SavedFloor;
    }

    private readonly XmlTreeBuilder _builder;
    private readonly XQueryConstructionOptions _options;
    private readonly XPathEvaluationContext? _context;
    private readonly int _maxNodeCount;
    private readonly List<Frame> _frames = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _scope = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _explicit = [];
    private readonly List<(XmlName Name, string Value, CopiedAnnotationMap.Snapshot? Copied)> _attributes = [];
    private readonly List<(int Index, CopiedAnnotationMap.Snapshot Snapshot)> _copied = [];
    private CopiedAnnotationMap.Snapshot? _pendingElement;
    private CopiedAnnotationMap.Snapshot? _pendingAttribute;
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _declared = [];
    private int _floor;

    // The part of the scope that the constructed parent of the copy in progress passes down: from the floor up to the mark.
    private int _copyFloor;
    private int _copyMark;
    private int _nodes;
    private bool _lastAtomic;
    private bool _textOpen;
    private bool _rootStarted;
    private bool _rootDone;
    private bool _completed;
    private int _generated;

    /// <summary>Initializes a new instance of the <see cref="XQueryConstructionSink"/> class.</summary>
    /// <param name="names">The name table of the new tree.</param>
    /// <param name="options">The <c>copy-namespaces</c> modes.</param>
    /// <param name="context">The context of the run, whose work budget is charged one unit per node and whose token is checked, or <see langword="null"/> for none.</param>
    /// <param name="maxNodeCount">The most nodes the tree may hold (an attribute and a namespace declaration count).</param>
    /// <param name="baseUri">The base URI of the new tree (the static base URI of the query), or <see langword="null"/> for none.</param>
    internal XQueryConstructionSink(
        XmlNameTable names,
        XQueryConstructionOptions options,
        XPathEvaluationContext? context = null,
        int maxNodeCount = int.MaxValue,
        string? baseUri = null
    )
    {
        ArgumentNullException.ThrowIfNull(names);

        _builder = new XmlTreeBuilder(names, null, false) { BaseUriString = baseUri };
        _options = options;
        _context = context;
        _maxNodeCount = maxNodeCount;
    }

    /// <summary>Gets the name table of the new tree; build the names that the calls take with it.</summary>
    internal XmlNameTable Names => _builder.Names;

    /// <summary>Starts a document node; it must be the first call.</summary>
    internal void StartDocument()
    {
        if (_rootStarted || _frames.Count != 0)
        {
            throw new InvalidOperationException("A document node must be the first node of the tree.");
        }

        _rootStarted = true;
        Charge();
        _builder.StartDocument(default);
        _frames.Add(new Frame { IsDocument = true });
    }

    /// <summary>Ends the document node.</summary>
    internal void EndDocument()
    {
        if (_frames.Count != 1 || !_frames[0].IsDocument)
        {
            throw new InvalidOperationException("EndDocument requires an open document node and no open element.");
        }

        _builder.EndDocument();
        _frames.Clear();
        _rootDone = true;
    }

    /// <summary>Starts an element that inherits the namespaces of its parent.</summary>
    /// <param name="name">The name of the element.</param>
    /// <exception cref="XQueryConstructionException"><c>XQDY0096</c>: the name uses the <c>xmlns</c> prefix or a reserved namespace wrongly.</exception>
    internal void StartElement(XmlName name)
    {
        CheckName(name, "XQDY0096");
        StartElementCore(name, true);
    }

    /// <summary>
    /// Starts an element that does not inherit the namespaces of its parent: its in-scope namespaces are the ones that it declares and the ones that its name and
    /// attribute names need. A direct constructor nested in another one uses this, because the prefixes that only the parent's name or attributes use are not in scope for it.
    /// </summary>
    /// <param name="name">The name of the element.</param>
    /// <exception cref="XQueryConstructionException"><c>XQDY0096</c>: the name uses the <c>xmlns</c> prefix or a reserved namespace wrongly.</exception>
    internal void StartIsolatedElement(XmlName name)
    {
        CheckName(name, "XQDY0096");
        StartElementCore(name, false);
    }

    /// <summary>Ends the open element.</summary>
    internal void EndElement()
    {
        if (_frames.Count == 0 || _frames[_frames.Count - 1].IsDocument)
        {
            throw new InvalidOperationException("EndElement requires an open element.");
        }

        Flush();
        var frame = _frames[_frames.Count - 1];
        _frames.RemoveAt(_frames.Count - 1);
        _builder.EndElement(frame.Name);
        PopScope(frame);
        _lastAtomic = false;
        _textOpen = false;
        if (_frames.Count == 0)
        {
            _rootDone = true;
        }
    }

    /// <summary>Adds an attribute to the open element, or makes a stand-alone attribute node when nothing is open.</summary>
    /// <param name="name">The name of the attribute.</param>
    /// <param name="value">The value.</param>
    /// <exception cref="XQueryConstructionException"><c>XQTY0024</c>, <c>XQDY0025</c>, <c>XQDY0044</c>, or <c>XPTY0004</c>.</exception>
    internal void Attribute(XmlName name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        name = WithPrefix(name);
        CheckName(name, "XQDY0044");
        AddAttribute(name, (IsXmlId(name) ? NormalizeId(value) : value).AsSpan());
    }

    /// <summary>Declares a namespace on the open element, as a namespace declaration attribute of a direct constructor does.</summary>
    /// <param name="prefix">The prefix, empty for the default namespace.</param>
    /// <param name="uri">The namespace URI, empty to undeclare the default namespace.</param>
    /// <exception cref="XQueryConstructionException"><c>XPTY0004</c> or <c>XQTY0024</c>: no element is open, or it has content already.</exception>
    internal void NamespaceDeclaration(string prefix, string uri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(uri);

        if (_frames.Count == 0 || _frames[_frames.Count - 1].IsDocument)
        {
            throw new XQueryConstructionException("XPTY0004", "A namespace declaration can only belong to an element.");
        }

        if (_frames[_frames.Count - 1].HasContent)
        {
            throw new XQueryConstructionException(
                "XQTY0024",
                "A namespace declaration cannot follow other content of an element."
            );
        }

        _explicit.Add((_builder.Names.Intern(prefix.AsSpan()), _builder.Names.Intern(uri.AsSpan())));
    }

    /// <summary>Adds text; an empty text adds nothing but ends the adjacency of atomic values.</summary>
    /// <param name="text">The text.</param>
    internal void Text(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        AddText(text.AsSpan());
        _lastAtomic = false;
    }

    /// <summary>Adds a comment.</summary>
    /// <param name="content">The content.</param>
    /// <exception cref="XQueryConstructionException"><c>XQDY0072</c>: the content has <c>--</c> or ends with <c>-</c>.</exception>
    internal void Comment(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (
            content.Contains("--", StringComparison.Ordinal)
            || (content.Length > 0 && content[content.Length - 1] == '-')
        )
        {
            throw new XQueryConstructionException(
                "XQDY0072",
                "The content of a comment cannot contain two adjacent hyphens or end with a hyphen."
            );
        }

        AddComment(content.AsSpan());
    }

    /// <summary>Adds a processing instruction; leading white space of the content is dropped.</summary>
    /// <param name="target">The target.</param>
    /// <param name="content">The content.</param>
    /// <exception cref="XQueryConstructionException"><c>XQDY0041</c>, <c>XQDY0064</c>, or <c>XQDY0026</c>.</exception>
    internal void ProcessingInstruction(string target, string content)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(content);

        if (!XmlNames.IsNCName(target.AsSpan()))
        {
            throw new XQueryConstructionException(
                "XQDY0041",
                "The target of a processing instruction must be an NCName."
            );
        }

        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            throw new XQueryConstructionException(
                "XQDY0064",
                "The target of a processing instruction cannot be 'xml' in any letter case."
            );
        }

        if (content.Contains("?>", StringComparison.Ordinal))
        {
            throw new XQueryConstructionException(
                "XQDY0026",
                "The content of a processing instruction cannot contain '?>'."
            );
        }

        AddProcessingInstruction(
            _builder.Names.Intern(target.AsSpan()),
            content.TrimStart(' ', '\t', '\r', '\n').AsSpan()
        );
    }

    /// <summary>
    /// Adds an item of the content sequence: a node is copied, an atomic value becomes text, and an array is flattened into the items
    /// of its members, recursively (XQuery 3.1, section 3.9.1.3).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <exception cref="XQueryConstructionException"><c>XQTY0105</c>: the item is a function item that is no array, which includes a map.</exception>
    internal void Item(in XdmItem item)
    {
        if (item.TryGetNode(out var node))
        {
            if (node.IsImplicitXml)
            {
                // Every element has the xml binding already, so the node adds nothing; it is namespace content all the same.
                CheckNamespaceNodeContext();
                return;
            }

            CopyNode(node.Node);
            return;
        }

        if (item.Kind == XdmItemKind.JNode)
        {
            // XPath 4.0 (constructing complex content): a JNode is replaced by its jvalue before the arrays are flattened.
            _ = item.TryGetJNode(out var jnode);
            var value = jnode.Value;
            for (var i = 0; i < value.Count; i++)
            {
                Item(value[i]);
            }

            return;
        }

        if (item.Kind == XdmItemKind.Function)
        {
            Flatten(in item);
            return;
        }

        Atomic(in item);
    }

    // A work list instead of recursion, so that the nesting depth of an array does not limit the stack: each entry is an array with the
    // position of its next member and the sequence of the member being read.
    private void Flatten(in XdmItem array)
    {
        var pending = new Stack<(XdmArray Array, int Member, XdmSequence Items, int Position)>();
        PushArray(pending, in array);
        while (pending.Count > 0)
        {
            var (current, member, items, position) = pending.Pop();
            if (position < items.Count)
            {
                pending.Push((current, member, items, position + 1));
                var next = items[position];
                if (next.Kind == XdmItemKind.Function)
                {
                    PushArray(pending, in next);
                }
                else
                {
                    Item(in next);
                }

                continue;
            }

            if (member + 1 < current.Size)
            {
                pending.Push((current, member + 1, current[member + 1], 0));
            }
        }
    }

    private static void PushArray(
        Stack<(XdmArray Array, int Member, XdmSequence Items, int Position)> pending,
        in XdmItem item
    )
    {
        if (!XdmArray.TryGet(in item, out var array) || array is null)
        {
            throw new XQueryConstructionException(
                "XQTY0105",
                "The content sequence of an element or document constructor contains a function item."
            );
        }

        if (array.Size > 0)
        {
            pending.Push((array, 0, array[0], 0));
        }
    }

    /// <summary>Adds an atomic value as text; it is separated by one space from an atomic value right before it.</summary>
    /// <param name="item">The atomic item.</param>
    /// <exception cref="XQueryConstructionException"><c>XPTY0004</c>: the value has no string form.</exception>
    internal void Atomic(in XdmItem item)
    {
        string? text;
        if (item.Kind == XdmItemKind.XsString)
        {
            _ = item.TryGetString(out text);
        }
        else if (item.Kind == XdmItemKind.UntypedAtomic)
        {
            _ = item.TryGetUntypedAtomic(out text);
        }
        else if (
            CastingCatalog.Default.Table.TryCast(in item, XdmTypeId.XsString, out var cast) == CastStatus.Ok
            && cast.TryGetString(out text)
        )
        {
            // Converted through the casting table.
        }
        else
        {
            throw new XQueryConstructionException("XPTY0004", "The atomic value cannot be converted to a string.");
        }

        if (_lastAtomic)
        {
            AddText(" ".AsSpan());
        }

        AddText(text!.AsSpan());
        _lastAtomic = true;
    }

    /// <summary>Copies a node with a new identity: an element with its attributes and descendants, a document by its children.</summary>
    /// <param name="node">The node to copy.</param>
    /// <exception cref="XQueryConstructionException"><c>XQTY0024</c>, <c>XQDY0025</c>, or <c>XPTY0004</c> for an attribute that is not allowed here.</exception>
    internal void CopyNode(XmlNode node)
    {
        _lastAtomic = false;
        switch (node.Kind)
        {
            case XmlNodeKind.Document:
                for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                {
                    CopyNode(child);
                }

                break;
            case XmlNodeKind.Element:
                CopySubtree(node);
                break;
            case XmlNodeKind.Attribute:
                // A copied attribute on its own has no element that carries the namespace bindings of its value along.
                RejectNamespaceSensitive(node);
                _pendingAttribute = SnapshotOf(node);
                AddAttribute(MapName(node), ValueOf(node));
                break;
            case XmlNodeKind.Namespace:
                AddNamespaceNode(node);
                break;
            case XmlNodeKind.Text:
                AddText(ValueOf(node));
                break;
            case XmlNodeKind.Comment:
                AddComment(ValueOf(node));
                break;
            case XmlNodeKind.ProcessingInstruction:
                AddProcessingInstruction(MapSymbol(node.Tree!.Names, node.Name.Local), ValueOf(node));
                break;
            default:
                // A document type or an entity reference node has no XDM counterpart.
                break;
        }
    }

    /// <summary>Completes the tree and returns its root: the document node, or the one node that was constructed.</summary>
    /// <returns>The root node; the tree has the next creation number.</returns>
    /// <exception cref="InvalidOperationException">An element is open, nothing was constructed, or the tree is complete.</exception>
    internal XmlNode Complete()
    {
        if (_completed)
        {
            throw new InvalidOperationException("The tree is complete.");
        }

        if (_frames.Count != 0)
        {
            throw new InvalidOperationException("A document or element is still open.");
        }

        if (!_rootStarted)
        {
            throw new InvalidOperationException("No node was constructed.");
        }

        _completed = true;
        var tree = _builder.Complete();
        _builder.Dispose();
        for (var i = 0; i < _copied.Count; i++)
        {
            CopiedAnnotationMap.Record(tree, _copied[i].Index, _copied[i].Snapshot);
        }

        return new XmlNode(tree, 0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (!_completed)
        {
            _builder.Dispose();
            _completed = true;
        }
    }

    private void StartElementCore(XmlName name, bool inherit)
    {
        EnterContent();
        Charge();
        _frames.Add(
            new Frame
            {
                Pending = true,
                Inherit = inherit,
                Name = name,
                Copied = _pendingElement,
                ScopeMark = _scope.Count,
                SavedFloor = _floor,
            }
        );
        _pendingElement = null;
        _explicit.Clear();
        _attributes.Clear();
        _lastAtomic = false;
        _textOpen = false;
    }

    // Content is about to be added: the open element stops accepting attributes and the top-level node rules are checked.
    private void EnterContent()
    {
        if (_frames.Count == 0)
        {
            if (_rootDone)
            {
                throw new InvalidOperationException(
                    "The tree has one top-level node; a second one needs a document node."
                );
            }

            _rootStarted = true;
            return;
        }

        Flush();
        var top = _frames[_frames.Count - 1];
        if (!top.HasContent)
        {
            top.HasContent = true;
            _frames[_frames.Count - 1] = top;
        }
    }

    private void AddAttribute(XmlName name, ReadOnlySpan<char> value)
    {
        var copied = _pendingAttribute;
        _pendingAttribute = null;
        if (_frames.Count == 0)
        {
            if (_rootDone || _rootStarted)
            {
                throw new InvalidOperationException(
                    "The tree has one top-level node; a second one needs a document node."
                );
            }

            Charge();
            _rootStarted = true;
            _rootDone = true;
            WriteAttribute(name, value);
            if (copied is { } kept)
            {
                _copied.Add((_builder.RowCount - 1, kept));
            }

            return;
        }

        var top = _frames[_frames.Count - 1];
        if (top.IsDocument)
        {
            throw new XQueryConstructionException("XPTY0004", "An attribute cannot be content of a document node.");
        }

        if (top.HasContent)
        {
            throw new XQueryConstructionException(
                "XQTY0024",
                "An attribute node cannot follow other content of an element."
            );
        }

        for (var i = 0; i < _attributes.Count; i++)
        {
            var other = _attributes[i].Name;
            if (other.Local == name.Local && other.NamespaceUri == name.NamespaceUri)
            {
                throw new XQueryConstructionException(
                    "XQDY0025",
                    "An element cannot have two attributes with the same expanded name."
                );
            }
        }

        Charge();
        _attributes.Add((name, value.ToString(), copied));
    }

    private void CheckNamespaceNodeContext()
    {
        if (_frames.Count == 0 || _frames[_frames.Count - 1].IsDocument)
        {
            throw new XQueryConstructionException("XPTY0004", "A namespace node can only be content of an element.");
        }

        if (_frames[_frames.Count - 1].HasContent)
        {
            throw new XQueryConstructionException(
                "XQTY0024",
                "A namespace node cannot follow other content of an element."
            );
        }
    }

    private void AddNamespaceNode(XmlNode node)
    {
        CheckNamespaceNodeContext();

        var names = node.Tree!.Names;
        var prefix = MapSymbol(names, node.Name.Local);
        var uri = _builder.Names.Intern(node.StringValue.AsSpan());
        var element = _frames[_frames.Count - 1].Name;

        // A default namespace cannot be bound on an element whose unprefixed name is in another namespace or in none.
        if (
            (prefix.IsEmpty && !uri.IsEmpty && element.Prefix.IsEmpty && element.NamespaceUri != uri)
            || _explicit.Exists(e => e.Prefix == prefix && e.Uri != uri)
        )
        {
            throw new XQueryConstructionException(
                "XQDY0102",
                "A namespace node conflicts with another namespace binding of the element."
            );
        }

        _explicit.Add((prefix, uri));
    }

    private void AddText(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return;
        }

        if (_frames.Count == 0)
        {
            // A stand-alone text node: later text merges into it, any other node is a second top-level node.
            if (_rootDone && !_textOpen)
            {
                throw new InvalidOperationException(
                    "The tree has one top-level node; a second one needs a document node."
                );
            }

            if (!_textOpen)
            {
                Charge();
            }

            _rootStarted = true;
            _rootDone = true;
            _textOpen = true;
            _builder.Text(text, XmlTextKind.Text);
            return;
        }

        EnterContent();
        if (!_textOpen)
        {
            Charge();
            _textOpen = true;
        }

        _builder.Text(text, XmlTextKind.Text);
    }

    private void AddComment(ReadOnlySpan<char> content)
    {
        EnterTopLevelLeaf();
        Charge();
        _builder.Comment(content);
        FinishLeaf();
    }

    private void AddProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> content)
    {
        EnterTopLevelLeaf();
        Charge();
        _builder.ProcessingInstruction(target, content);
        FinishLeaf();
    }

    private void EnterTopLevelLeaf()
    {
        _textOpen = false;
        EnterContent();
    }

    private void FinishLeaf()
    {
        _lastAtomic = false;
        _textOpen = false;
        if (_frames.Count == 0)
        {
            _rootDone = true;
        }
    }

    // Writes the held-back start tag of the open element: declarations, namespace fix-up, then the attributes.
    private void Flush()
    {
        var index = _frames.Count - 1;
        var frame = _frames[index];
        if (!frame.Pending)
        {
            return;
        }

        frame.Pending = false;
        if (!frame.Inherit)
        {
            _floor = _scope.Count;
        }

        _frames[index] = frame;
        _declared.Clear();

        for (var i = 0; i < _explicit.Count; i++)
        {
            var (prefix, uri) = _explicit[i];
            // The prefix xml is bound everywhere and is never declared.
            if (!IsXml(uri) && !_declared.Exists(d => d.Prefix == prefix) && (Lookup(prefix) != uri || !frame.Inherit))
            {
                Declare(prefix, uri);
            }
        }

        var name = frame.Name;

        // A namespace node or declaration that takes the prefix of the element name wins; the name gets another prefix.
        if (!name.Prefix.IsEmpty && DeclaredOnElement(name.Prefix, frame.ScopeMark))
        {
            name = FixupAttribute(name, frame.ScopeMark);
            frame.Name = name;
            _frames[index] = frame;
        }

        Fixup(name.Prefix, name.NamespaceUri, true);
        for (var i = 0; i < _attributes.Count; i++)
        {
            var (attributeName, value, copied) = _attributes[i];
            _attributes[i] = (FixupAttribute(attributeName, frame.ScopeMark), value, copied);
        }

        _builder.StartElement(name, default, frame.Inherit);
        if (frame.Copied is { } copiedElement)
        {
            _copied.Add((_builder.RowCount - 1, copiedElement));
        }

        for (var i = 0; i < _declared.Count; i++)
        {
            _builder.NamespaceDeclaration(_declared[i].Prefix, _declared[i].Uri);
        }

        for (var i = 0; i < _attributes.Count; i++)
        {
            WriteAttribute(_attributes[i].Name, _attributes[i].Value.AsSpan());
            if (_attributes[i].Copied is { } copiedAttribute)
            {
                _copied.Add((_builder.RowCount - 1, copiedAttribute));
            }
        }

        _builder.EndAttributes();
        _attributes.Clear();
        _explicit.Clear();
    }

    private void Fixup(XmlSymbol prefix, XmlSymbol uri, bool isElement)
    {
        if (uri.IsEmpty)
        {
            if (isElement && !Lookup(default).IsEmpty)
            {
                Declare(default, default);
            }

            return;
        }

        if (IsXml(uri) || Lookup(prefix) == uri)
        {
            return;
        }

        Declare(prefix, uri);
    }

    private XmlName FixupAttribute(XmlName name, int mark)
    {
        var uri = name.NamespaceUri;
        if (uri.IsEmpty || IsXml(uri))
        {
            return name;
        }

        var prefix = name.Prefix;
        if (!prefix.IsEmpty && Lookup(prefix) == uri)
        {
            return name;
        }

        if (!prefix.IsEmpty && !DeclaredOnElement(prefix, mark))
        {
            Declare(prefix, uri);
            return name;
        }

        // The default namespace does not apply to attributes and the prefix is taken: use a prefix that is bound to the
        // namespace already, or a generated one.
        for (var i = _scope.Count - 1; i >= _floor; i--)
        {
            var (p, u) = _scope[i];
            if (u == uri && !p.IsEmpty && Lookup(p) == uri)
            {
                return new XmlName(p, name.Local, uri);
            }
        }

        XmlSymbol generated;
        do
        {
            _generated++;
            generated = _builder.Names.Intern(("ns" + _generated.ToString(CultureInfo.InvariantCulture)).AsSpan());
        } while (!Lookup(generated).IsEmpty || DeclaredOnElement(generated, mark));

        Declare(generated, uri);
        return new XmlName(generated, name.Local, uri);
    }

    private bool DeclaredOnElement(XmlSymbol prefix, int mark)
    {
        for (var i = mark; i < _scope.Count; i++)
        {
            if (_scope[i].Prefix == prefix)
            {
                return true;
            }
        }

        return false;
    }

    private void Declare(XmlSymbol prefix, XmlSymbol uri)
    {
        Charge();
        _declared.Add((prefix, uri));
        _scope.Add((prefix, uri));
    }

    private XmlSymbol Lookup(XmlSymbol prefix)
    {
        for (var i = _scope.Count - 1; i >= _floor; i--)
        {
            if (_scope[i].Prefix == prefix)
            {
                return _scope[i].Uri;
            }
        }

        return default;
    }

    private void PopScope(Frame frame)
    {
        if (_scope.Count > frame.ScopeMark)
        {
            _scope.RemoveRange(frame.ScopeMark, _scope.Count - frame.ScopeMark);
        }

        _floor = frame.SavedFloor;
    }

    // A computed name can have a namespace and no prefix, which an attribute cannot (section 3.7.3.2): the XML namespace takes
    // "xml", a parentless attribute takes a generated prefix. On an element, the namespace fix-up chooses it.
    private XmlName WithPrefix(XmlName name)
    {
        if (!name.Prefix.IsEmpty || name.NamespaceUri.IsEmpty)
        {
            return name;
        }

        var prefix =
            IsXml(name.NamespaceUri) ? "xml"
            : _frames.Count == 0 ? "ns1"
            : string.Empty;
        return prefix.Length == 0
            ? name
            : new XmlName(_builder.Names.Intern(prefix.AsSpan()), name.Local, name.NamespaceUri);
    }

    private bool IsXml(XmlSymbol uri) =>
        string.Equals(_builder.Names.GetString(uri), XmlNamespace, StringComparison.Ordinal);

    // xml:id processing (sections 3.7.1.1 and 3.7.3.2): leading and trailing whitespace dropped, each run of whitespace inside one space.
    private static string NormalizeId(string value)
    {
        var builder = new StringBuilder(value.Length);
        var pending = false;
        foreach (var c in value)
        {
            if (c is ' ' or '\t' or '\r' or '\n')
            {
                pending = builder.Length > 0;
                continue;
            }

            if (pending)
            {
                _ = builder.Append(' ');
                pending = false;
            }

            _ = builder.Append(c);
        }

        return builder.ToString();
    }

    private bool IsXmlId(XmlName name) =>
        !name.NamespaceUri.IsEmpty
        && IsXml(name.NamespaceUri)
        && string.Equals(_builder.Names.GetString(name.Local), "id", StringComparison.Ordinal);

    // The tree has no type information; the DTD type ID gives an xml:id attribute its is-id property, only for an NCName value.
    private void WriteAttribute(XmlName name, ReadOnlySpan<char> value)
    {
        _builder.Attribute(name, value);
        if (IsXmlId(name) && XmlNames.IsNCName(value))
        {
            _builder.AttributeInfo(new ValidationAttributeInfo(default, default, DtdAttributeType.Id, true, default));
        }
    }

    private void CheckName(XmlName name, string code)
    {
        var names = _builder.Names;
        var uri = name.NamespaceUri.IsEmpty ? string.Empty : names.GetString(name.NamespaceUri);
        var prefix = name.Prefix.IsEmpty ? string.Empty : names.GetString(name.Prefix);
        var local = names.GetString(name.Local);
        var bad =
            string.Equals(uri, XmlnsNamespace, StringComparison.Ordinal)
            || string.Equals(prefix, "xmlns", StringComparison.Ordinal)
            || (code == "XQDY0044" && prefix.Length == 0 && uri.Length == 0 && local == "xmlns")
            || (
                string.Equals(uri, XmlNamespace, StringComparison.Ordinal)
                    != string.Equals(prefix, "xml", StringComparison.Ordinal)
                && (uri.Length != 0 || prefix.Length != 0)
            );
        if (bad)
        {
            throw new XQueryConstructionException(
                code,
                "The name uses the xmlns or xml prefix or namespace in a way that is not allowed."
            );
        }
    }

    // Copies an element and its descendants without recursion.
    private void CopySubtree(XmlNode root)
    {
        var node = root;
        while (true)
        {
            var isRoot = node == root;
            switch (node.Kind)
            {
                case XmlNodeKind.Element:
                    EnterCopiedElement(node, isRoot);
                    var first = node.FirstChild;
                    if (!first.IsEmpty)
                    {
                        node = first;
                        continue;
                    }

                    break;
                default:
                    CopyNode(node);
                    break;
            }

            while (true)
            {
                if (node.Kind == XmlNodeKind.Element)
                {
                    EndElement();
                }

                if (node == root)
                {
                    return;
                }

                var next = node.NextSibling;
                if (!next.IsEmpty)
                {
                    node = next;
                    break;
                }

                node = node.Parent;
            }
        }
    }

    private void EnterCopiedElement(XmlNode element, bool isRoot)
    {
        // Under preserve the copy keeps the in-scope namespaces of its source, so the bindings of a QName value travel with it; under no-preserve they do not.
        if (!_options.PreserveNamespaces)
        {
            RejectNamespaceSensitive(element);
            for (var at = element.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
            {
                RejectNamespaceSensitive(at);
            }
        }

        var declares = _options.PreserveNamespaces && (isRoot || OwnsNamespaces(element));

        // Under no-inherit a descendant with namespaces of its own takes exactly those: it may lack some of its parent's,
        // because it was copied with no-inherit before. One that shares the namespaces of its parent has nothing to lose.
        var inherit = _frames.Count == 0 || _options.InheritNamespaces || (!isRoot && !declares);
        _pendingElement = SnapshotOf(element);
        var name = MapName(element);
        StartElementCore(name, inherit);
        if (isRoot)
        {
            _copyFloor = _floor;
            _copyMark = _scope.Count;
        }

        if (declares)
        {
            var names = element.Tree!.Names;
            for (var ns = element.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
            {
                _explicit.Add((MapSymbol(names, ns.Name.Local), _builder.Names.Intern(ns.StringValue.AsSpan())));
            }
        }

        for (var at = element.FirstAttribute; !at.IsEmpty; at = at.NextAttribute)
        {
            Charge();
            _attributes.Add((MapName(at), ValueOf(at).ToString(), SnapshotOf(at)));
        }

        if (!isRoot && !_options.PreserveNamespaces && (_scope.Count > _copyMark || !_options.InheritNamespaces))
        {
            TakeNamespacesOfTheConstructedParent(name);
        }
    }

    // Under no-preserve a descendant of a copy does not take the bindings that its copied ancestors declare for their own names. It has the ones of its own
    // names and, under inherit, those of the constructed element that received the copy.
    private void TakeNamespacesOfTheConstructedParent(XmlName name)
    {
        var frame = _frames[_frames.Count - 1];
        frame.Inherit = false;
        _frames[_frames.Count - 1] = frame;
        if (!_options.InheritNamespaces)
        {
            return;
        }

        for (var i = _copyMark - 1; i >= _copyFloor; i--)
        {
            var (prefix, uri) = _scope[i];
            var taken =
                (prefix == name.Prefix && uri != name.NamespaceUri)
                || _attributes.Exists(a => !prefix.IsEmpty && a.Name.Prefix == prefix && a.Name.NamespaceUri != uri);
            if (!taken && !uri.IsEmpty && !_explicit.Exists(e => e.Prefix == prefix))
            {
                _explicit.Add((prefix, uri));
            }
        }
    }

    // XQTY0086: construction mode preserve keeps the type of a copy, and a typed value that depends on namespace bindings (xs:QName, xs:NOTATION,
    // and every type that restricts, lists, or unites them) is no longer valid when the bindings are left behind. The typed value decides, not the
    // annotation alone, so that a list or a union is covered. An untyped node, and a node of a tree the host did not annotate, has no such value.
    private void RejectNamespaceSensitive(XmlNode node)
    {
        if (!_options.PreserveTypes || _context is null)
        {
            return;
        }

        var annotations = _context.Annotations;
        var item = new XPathNode(node);
        if (!annotations.HasTypedValue(in item) || !annotations.TryGetTypedValues(in item, out var values))
        {
            return;
        }

        for (var i = 0; i < values.Count; i++)
        {
            if (values[i].Kind is XdmItemKind.QName or XdmItemKind.Notation)
            {
                throw new XQueryConstructionException(
                    "XQTY0086",
                    "The typed value of a copied node is namespace-sensitive, and the namespace bindings of its source are not copied with it."
                );
            }
        }
    }

    // Construction mode preserve: a copy keeps the annotation of its source, read through the annotation source of the context so that the copy of a copy keeps it too.
    private CopiedAnnotationMap.Snapshot? SnapshotOf(XmlNode node)
    {
        if (!_options.PreserveTypes || _context is null)
        {
            return null;
        }

        return CopiedAnnotationMap.TrySnapshot(_context.Annotations, new XPathNode(node), out var snapshot)
            ? snapshot
            : null;
    }

    private static bool OwnsNamespaces(XmlNode element) =>
        element.Tree is not XmlDocumentTree tree || tree.IsNamespaceOwner(element.Index);

    private XmlName MapName(XmlNode node)
    {
        var name = node.Name;
        var names = node.Tree!.Names;
        return ReferenceEquals(names, _builder.Names)
            ? name
            : new XmlName(
                MapSymbol(names, name.Prefix),
                MapSymbol(names, name.Local),
                MapSymbol(names, name.NamespaceUri)
            );
    }

    private XmlSymbol MapSymbol(XmlNameTable source, XmlSymbol symbol) =>
        symbol.IsEmpty ? default
        : ReferenceEquals(source, _builder.Names) ? symbol
        : _builder.Names.Intern(source.GetString(symbol).AsSpan());

    private static ReadOnlySpan<char> ValueOf(XmlNode node) =>
        node.Tree is XmlDocumentTree tree ? tree.GetValueSpan(node.Index) : node.StringValue.AsSpan();

    private void Charge()
    {
        if (++_nodes > _maxNodeCount)
        {
            throw new XQueryConstructionException(
                XQueryConstructionException.NodeCountExceeded,
                "The constructed tree exceeds the node count limit."
            );
        }

        if (_context?.WorkBudget is { } budget && !budget.Charge(1))
        {
            throw new XQueryConstructionException(
                XQueryConstructionException.WorkBudgetExceeded,
                "The work budget of the evaluation is exhausted."
            );
        }

        _context?.ObserveCancellation(1);
    }
}
