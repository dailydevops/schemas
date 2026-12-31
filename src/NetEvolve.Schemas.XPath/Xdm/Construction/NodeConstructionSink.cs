namespace NetEvolve.Schemas.XPath.Xdm.Construction;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The construction sink of the node constructors (XQuery 1.0, section 3.7, and XPath 4.0, section 4.12): it creates one new tree on <see cref="XmlTreeBuilder"/> from a sequence of calls and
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
internal sealed class NodeConstructionSink : IDisposable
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
        internal int ScopeMark;
        internal int SavedFloor;
    }

    private readonly XmlTreeBuilder _builder;
    private readonly NodeConstructionOptions _options;
    private readonly XPathEvaluationContext? _context;
    private readonly int _maxNodeCount;
    private readonly List<Frame> _frames = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _scope = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _explicit = [];
    private readonly List<(XmlName Name, string Value)> _attributes = [];
    private readonly List<(XmlSymbol Prefix, XmlSymbol Uri)> _declared = [];
    private int _floor;
    private int _nodes;
    private bool _lastAtomic;
    private bool _textOpen;
    private bool _rootStarted;
    private bool _rootDone;
    private bool _completed;
    private int _generated;

    /// <summary>Initializes a new instance of the <see cref="NodeConstructionSink"/> class.</summary>
    /// <param name="names">The name table of the new tree.</param>
    /// <param name="options">The <c>copy-namespaces</c> modes.</param>
    /// <param name="context">The context of the run, whose work budget is charged one unit per node and whose token is checked, or <see langword="null"/> for none.</param>
    /// <param name="maxNodeCount">The most nodes the tree may hold (an attribute and a namespace declaration count).</param>
    internal NodeConstructionSink(
        XmlNameTable names,
        NodeConstructionOptions options,
        XPathEvaluationContext? context = null,
        int maxNodeCount = int.MaxValue
    )
    {
        ArgumentNullException.ThrowIfNull(names);

        _builder = new XmlTreeBuilder(names, null, false);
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
    /// <exception cref="NodeConstructionException"><c>XQDY0096</c>: the name uses the <c>xmlns</c> prefix or a reserved namespace wrongly.</exception>
    internal void StartElement(XmlName name)
    {
        CheckName(name, "XQDY0096");
        StartElementCore(name, true);
    }

    /// <summary>Ends the open element.</summary>
    internal string? BaseUri
    {
        set => _builder.BaseUriString = value;
    }

    // fn:update: a retained node keeps its own in-scope namespaces, even under a renamed parent; a contributed one inherits.
    internal bool CopiesOwnNamespacesOnly { get; set; }

    // fn:update: an attribute named xml:id has the is-id property.
    internal bool MarkXmlId { get; set; }

    // fn:update replaces the string value of a processing instruction as it is, without stripping leading whitespace.
    internal void ProcessingInstructionValue(string target, string content)
    {
        if (content.Contains("?>", StringComparison.Ordinal))
        {
            throw new NodeConstructionException(
                "XQDY0026",
                "The content of a processing instruction cannot contain '?>'."
            );
        }

        AddProcessingInstruction(_builder.Names.Intern(target.AsSpan()), content.AsSpan());
    }

    // An element with the in-scope namespaces of another element and nothing inherited from the parent (fn:update). The binding
    // of the prefix of the name is left to the fix-up, so a renamed element replaces it.
    internal void StartElement(XmlName name, XmlNode namespaces)
    {
        CheckName(name, "XQDY0096");
        StartElementCore(name, false);
        var names = namespaces.Tree!.Names;
        for (var ns = namespaces.FirstNamespace; !ns.IsEmpty; ns = ns.NextNamespace)
        {
            var prefix = MapSymbol(names, ns.Name.Local);
            if (prefix != name.Prefix)
            {
                _explicit.Add((prefix, _builder.Names.Intern(ns.StringValue.AsSpan())));
            }
        }
    }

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
    /// <exception cref="NodeConstructionException"><c>XQTY0024</c>, <c>XQDY0025</c>, <c>XQDY0044</c>, or <c>XPTY0004</c>.</exception>
    internal void Attribute(XmlName name, string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        name = WithPrefix(name);
        CheckName(name, "XQDY0044");
        AddAttribute(name, value.AsSpan());
    }

    /// <summary>Makes a stand-alone namespace node, the result of a computed namespace constructor.</summary>
    /// <param name="prefix">The prefix; empty for the default namespace.</param>
    /// <param name="uri">The namespace URI.</param>
    /// <exception cref="InvalidOperationException">A node was constructed before.</exception>
    internal void NamespaceNode(string prefix, string uri)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(uri);

        if (_frames.Count != 0 || _rootDone || _rootStarted)
        {
            throw new InvalidOperationException("The tree has one top-level node; a second one needs a document node.");
        }

        Charge();
        _rootStarted = true;
        _rootDone = true;
        _builder.NamespaceDeclaration(_builder.Names.Intern(prefix.AsSpan()), _builder.Names.Intern(uri.AsSpan()));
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
    /// <exception cref="NodeConstructionException"><c>XQDY0072</c>: the content has <c>--</c> or ends with <c>-</c>.</exception>
    internal void Comment(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (
            content.Contains("--", StringComparison.Ordinal)
            || (content.Length > 0 && content[content.Length - 1] == '-')
        )
        {
            throw new NodeConstructionException(
                "XQDY0072",
                "The content of a comment cannot contain two adjacent hyphens or end with a hyphen."
            );
        }

        AddComment(content.AsSpan());
    }

    /// <summary>Adds a processing instruction; leading white space of the content is dropped.</summary>
    /// <param name="target">The target.</param>
    /// <param name="content">The content.</param>
    /// <exception cref="NodeConstructionException"><c>XQDY0041</c>, <c>XQDY0064</c>, or <c>XQDY0026</c>.</exception>
    internal void ProcessingInstruction(string target, string content)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(content);

        if (!XmlNames.IsNCName(target.AsSpan()))
        {
            throw new NodeConstructionException(
                "XQDY0041",
                "The target of a processing instruction must be an NCName."
            );
        }

        if (string.Equals(target, "xml", StringComparison.OrdinalIgnoreCase))
        {
            throw new NodeConstructionException(
                "XQDY0064",
                "The target of a processing instruction cannot be 'xml' in any letter case."
            );
        }

        if (content.Contains("?>", StringComparison.Ordinal))
        {
            throw new NodeConstructionException(
                "XQDY0026",
                "The content of a processing instruction cannot contain '?>'."
            );
        }

        AddProcessingInstruction(
            _builder.Names.Intern(target.AsSpan()),
            content.TrimStart(' ', '\t', '\r', '\n').AsSpan()
        );
    }

    /// <summary>Adds an item of the content sequence: a node is copied, an atomic value becomes text.</summary>
    /// <param name="item">The item.</param>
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
            throw new NodeConstructionException(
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
    /// <exception cref="NodeConstructionException"><c>XPTY0004</c>: the value has no string form.</exception>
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
            throw new NodeConstructionException("XPTY0004", "The atomic value cannot be converted to a string.");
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
    /// <exception cref="NodeConstructionException"><c>XQTY0024</c>, <c>XQDY0025</c>, or <c>XPTY0004</c> for an attribute that is not allowed here.</exception>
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
                ScopeMark = _scope.Count,
                SavedFloor = _floor,
            }
        );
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
            _builder.Attribute(name, value);
            MarkId(name);
            return;
        }

        var top = _frames[_frames.Count - 1];
        if (top.IsDocument)
        {
            throw new NodeConstructionException("XPTY0004", "An attribute cannot be content of a document node.");
        }

        if (top.HasContent)
        {
            throw new NodeConstructionException(
                "XQTY0024",
                "An attribute node cannot follow other content of an element."
            );
        }

        for (var i = 0; i < _attributes.Count; i++)
        {
            var other = _attributes[i].Name;
            if (other.Local == name.Local && other.NamespaceUri == name.NamespaceUri)
            {
                throw new NodeConstructionException(
                    "XQDY0025",
                    "An element cannot have two attributes with the same expanded name."
                );
            }
        }

        Charge();
        _attributes.Add((name, value.ToString()));
    }

    private void CheckNamespaceNodeContext()
    {
        if (_frames.Count == 0 || _frames[_frames.Count - 1].IsDocument)
        {
            throw new NodeConstructionException("XPTY0004", "A namespace node can only be content of an element.");
        }

        if (_frames[_frames.Count - 1].HasContent)
        {
            throw new NodeConstructionException(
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

        // A default namespace cannot be bound on an element whose unprefixed name is in another namespace or in none (XPath 4.0, 4.12.3.1).
        if (
            (prefix.IsEmpty && !uri.IsEmpty && element.Prefix.IsEmpty && element.NamespaceUri != uri)
            || _explicit.Exists(e => e.Prefix == prefix && e.Uri != uri)
        )
        {
            throw new NodeConstructionException(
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
        Fixup(name.Prefix, name.NamespaceUri, true);
        for (var i = 0; i < _attributes.Count; i++)
        {
            var (attributeName, value) = _attributes[i];
            _attributes[i] = (FixupAttribute(attributeName, frame.ScopeMark), value);
        }

        _builder.StartElement(name, default, frame.Inherit);
        for (var i = 0; i < _declared.Count; i++)
        {
            _builder.NamespaceDeclaration(_declared[i].Prefix, _declared[i].Uri);
        }

        for (var i = 0; i < _attributes.Count; i++)
        {
            _builder.Attribute(_attributes[i].Name, _attributes[i].Value.AsSpan());
            MarkId(_attributes[i].Name);
        }

        _builder.EndAttributes();
        _attributes.Clear();
        _explicit.Clear();
    }

    private void MarkId(XmlName name)
    {
        if (
            MarkXmlId
            && !name.NamespaceUri.IsEmpty
            && IsXml(name.NamespaceUri)
            && _builder.Names.GetString(name.Local) == "id"
        )
        {
            _builder.AttributeInfo(new ValidationAttributeInfo(default, default, DtdAttributeType.Id, true, default));
        }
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

    // A computed name can have a namespace and no prefix, which an attribute cannot (XPath 4.0, 4.12.3.2): the XML namespace takes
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
            throw new NodeConstructionException(
                code,
                "The name uses the xmlns or xml prefix or namespace in a way that is not allowed."
            );
        }
    }

    // Copies an element and its descendants without recursion; the descendants of a copied element inherit as usual.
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
        var inherit = CopiesOwnNamespacesOnly
            ? _frames.Count == 0 || !(isRoot || OwnsNamespaces(element))
            : !isRoot || _frames.Count == 0 || _options.InheritNamespaces;
        StartElementCore(MapName(element), inherit);
        if (_options.PreserveNamespaces && (isRoot || OwnsNamespaces(element)))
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
            _attributes.Add((MapName(at), ValueOf(at).ToString()));
        }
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
            throw new NodeConstructionException(
                NodeConstructionException.NodeCountExceeded,
                "The constructed tree exceeds the node count limit."
            );
        }

        if (_context?.WorkBudget is { } budget && !budget.Charge(1))
        {
            throw new NodeConstructionException(
                NodeConstructionException.WorkBudgetExceeded,
                "The work budget of the evaluation is exhausted."
            );
        }

        _context?.ObserveCancellation(1);
    }
}
