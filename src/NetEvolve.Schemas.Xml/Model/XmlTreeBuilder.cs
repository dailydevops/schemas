namespace NetEvolve.Schemas.Xml.Model;

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// An <see cref="IXmlSink"/> that builds an immutable <see cref="XmlDocumentTree"/>; it serves loaded documents, temporary trees
/// and fragments alike.
/// </summary>
/// <remarks>
/// <para>
/// Events arrive in the order of the sink contract. <see cref="StartDocument"/> is optional: without it the tree is a
/// fragment whose first top-level node is the root, parentless like <c>root()</c> expects. The first node of a fragment may
/// also be a single attribute (<see cref="Attribute"/>) or namespace node (<see cref="NamespaceDeclaration"/>); no other node
/// follows it. Consecutive <see cref="Text"/> events form one text node; empty text
/// creates no node. A <see cref="Doctype"/> event adds no node unless <see cref="PreserveDtdNodes"/> is set; the following
/// <see cref="DoctypeDeclarations"/> event adds the unparsed entities and the notations of the document type declaration to the
/// next tree, in declaration order, after those added by hand.
/// </para>
/// <para>
/// With <see cref="PreserveDtdNodes"/> the builder keeps the document type declaration as a <see cref="XmlNodeKind.DocumentType"/>
/// node and each pair of <see cref="StartEntityReference"/> and <see cref="EndEntityReference"/> as an
/// <see cref="XmlNodeKind.EntityReference"/> node that holds the expansion. Neither is part of the Data Model, so
/// <see cref="XmlNode.FirstChild"/>, <see cref="XmlNode.NextSibling"/>, and the XPath axes skip them and see the expansion as content of the
/// parent; <see cref="XmlNode.FirstInterchangeChild"/> sees all. Text next to an entity reference is not merged across it.
/// Without the option the references are transparent: their expansion is plain content.
/// </para>
/// <para>
/// Working columns are pooled and kept across <see cref="Complete"/> calls, so one builder can build many trees; only the
/// final arrays of each tree are allocated. A builder is not thread-safe. A name table created by the builder is frozen by
/// <see cref="Complete"/>; a table passed to the constructor is never frozen by the library.
/// </para>
/// <para>
/// Limitation: <see cref="XmlDocumentTree"/> does not materialize the implicit <c>xml</c> namespace node. The loaders charge
/// the namespace rows against <c>MaxNodeCount</c> (the reader does not count namespace declarations as nodes) and an element
/// whose declarations repeat what is in scope shares the rows of its owner; further limit accounting (text length) is out of
/// scope here and belongs to XML-08.
/// </para>
/// </remarks>
public sealed class XmlTreeBuilder
    : IXmlAttributeInfoSink,
        IXmlDoctypeDeclarationsSink,
        IXmlEntityReferenceSink,
        IDisposable
{
    private readonly bool _ownsNames;
    private readonly bool _trackPositions;
    private string? _documentUri;
    private readonly XmlTreeRows _rows = new();
    private readonly PooledBuffer<XmlPosition> _positions = new();
    private readonly PooledBuffer<int> _positionRows = new();
    private readonly PooledBuffer<char> _text = new();
    private readonly PooledBuffer<char> _other = new();
    private readonly PooledBuffer<int> _factRows = new();
    private readonly PooledBuffer<byte> _factValues = new();
    private readonly PooledBuffer<NamespaceBinding> _declared = new();
    private readonly PooledBuffer<NamespaceBinding> _scope = new();
    private readonly List<XmlUnparsedEntity> _unparsedEntities = [];
    private readonly List<XmlNotation> _notations = [];
    private readonly List<string> _parsedEntityNames = [];
    private readonly List<(int Start, string? Uri)> _entityBases = [];
    private string? _documentBase;
    private string? _currentBase;
    private bool _baseSeen;
    private string _version = "1.0";
    private int[] _open = new int[16];
    private int _depth;
    private XmlNameTable _nameTable;
    private Dictionary<string, int>? _ids;
    private int _openText = XmlTree.NoNode;
    private int _lastAttribute = XmlTree.NoNode;
    private bool _inTag;
    private int _doctypeRow = XmlTree.NoNode;
    private string? _doctypePublicId;
    private string? _doctypeSystemId;
    private bool _hasMarkup;
    private bool _documentElementSeen;
    private bool _inheritNamespaces = true;
    private int _namespaceRows;
    private XmlPosition _tagPosition;

    /// <summary>Initializes a new instance of the <see cref="XmlTreeBuilder"/> class.</summary>
    /// <param name="names">A shared name table, or <see langword="null"/> for one table per tree that the builder owns and freezes.</param>
    /// <param name="documentUri">The document URI of the trees, or <see langword="null"/> for none.</param>
    /// <param name="trackPositions">Whether element start positions are stored.</param>
    public XmlTreeBuilder(XmlNameTable? names = null, Uri? documentUri = null, bool trackPositions = true)
    {
        _ownsNames = names is null;
        _nameTable = names ?? CreateOwnedTable();
        _documentUri = documentUri?.OriginalString;
        _trackPositions = trackPositions;
    }

    // The document URI as the system identifier string: System.Uri limits its length and normalizes it differently per runtime.
    internal XmlTreeBuilder(XmlNameTable? names, string? documentUri)
        : this(names) => _documentUri = documentUri;

    // For a caller that also sets trackPositions, which the constructor above cannot take.
    internal string? DocumentUriString
    {
        get => _documentUri;
        set => _documentUri = value;
    }

    /// <inheritdoc />
    public XmlNameTable Names => _nameTable;

    /// <summary>Gets or sets a value indicating whether the trees keep the document type declaration and the entity references as nodes; the default is <see langword="false"/>.</summary>
    /// <remarks>See the remarks of the type. Set it before the first event of a tree.</remarks>
    public bool PreserveDtdNodes { get; set; }

    /// <summary>Gets or sets the base URI of the trees that has no document URI, or <see langword="null"/> for none.</summary>
    /// <remarks>
    /// The nodes report it as their base URI while <c>document-uri</c> of the document node stays empty, as for a document
    /// that was parsed from a string. A document URI given to the constructor takes precedence as the base URI.
    /// </remarks>
    public Uri? BaseUri
    {
        get => XmlDocumentTree.ViewOf(BaseUriString);
        set => BaseUriString = value?.OriginalString;
    }

    internal string? BaseUriString { get; set; }

    // The most namespace rows one tree may hold, charged in FlushTag; the loaders set the MaxNodeCount of the options.
    internal int MaxNamespaceRows { get; set; } = int.MaxValue;

    // Reports the base URI of the entity whose text the reader is reading; set by the loader for a document with a DTD.
    // Each new row polls it, and a change starts a range of the table that maps the rows to the entity they come from.
    internal Func<string?>? EntityBaseUri { get; set; }

    /// <summary>Adds an unparsed entity declaration to the tree that <see cref="Complete"/> returns next.</summary>
    /// <param name="entity">The declaration.</param>
    public void AddUnparsedEntity(XmlUnparsedEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        _unparsedEntities.Add(entity);
    }

    /// <summary>Adds the name of a parsed general entity to the tree that <see cref="Complete"/> returns next.</summary>
    /// <param name="name">The entity name.</param>
    public void AddParsedEntityName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _parsedEntityNames.Add(name);
    }

    /// <summary>Adds a notation declaration to the tree that <see cref="Complete"/> returns next.</summary>
    /// <param name="notation">The declaration.</param>
    public void AddNotation(XmlNotation notation)
    {
        ArgumentNullException.ThrowIfNull(notation);
        _notations.Add(notation);
    }

    /// <summary>
    /// Registers an ID value for the innermost open element; the hook for the packages that evaluate ID declarations.
    /// The first registration of a value wins.
    /// </summary>
    /// <param name="id">The ID value.</param>
    public void RegisterId(string id)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(id);

        var element = _depth == 0 ? XmlTree.NoNode : _open[_depth - 1];
        if (element == XmlTree.NoNode || KindOf(element) != XmlNodeKind.Element)
        {
            throw new InvalidOperationException("An ID can only be registered while an element is open.");
        }

        _ids ??= new Dictionary<string, int>(StringComparer.Ordinal);
        if (!_ids.TryGetValue(id, out _))
        {
            _ids[id] = element;
        }
    }

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration)
    {
        if (_rows.Count != 0)
        {
            throw new InvalidOperationException("The document node must be the first node of a tree.");
        }

        _version =
            declaration.Version.IsEmpty ? "1.0"
            : declaration.Version.SequenceEqual("1.1".AsSpan()) ? "1.1"
            : declaration.Version.SequenceEqual("1.0".AsSpan()) ? "1.0"
            : declaration.Version.ToString();
        Push(AddRow(XmlNodeKind.Document, XmlTree.NoNode, default, default));
    }

    /// <inheritdoc />
    public void EndDocument()
    {
        FlushTag();
        if (_depth != 1 || KindOf(_open[0]) != XmlNodeKind.Document)
        {
            throw new InvalidOperationException("EndDocument requires an open document node and no open element.");
        }

        _openText = XmlTree.NoNode;
        _depth = 0;
    }

    /// <inheritdoc />
    /// <remarks>The element inherits the namespace nodes of its parent; it is the same as <see cref="StartElement(XmlName, XmlPosition, bool)"/> with <see langword="true"/>.</remarks>
    public void StartElement(XmlName name, XmlPosition position) => StartElement(name, position, true);

    /// <summary>Starts an element and chooses whether it inherits the namespace nodes of its parent element.</summary>
    /// <param name="name">The name of the element.</param>
    /// <param name="position">The start position of the element.</param>
    /// <param name="inheritNamespaces">
    /// <see langword="true"/> to give the element the in-scope namespace nodes of its parent plus the ones it declares;
    /// <see langword="false"/> to give it only the namespaces that are declared on it, so a caller that wants the namespaces
    /// its names need declares them. The descendants of the element inherit from it as usual, and an undeclaration (an empty
    /// URI) of a prefix still removes the prefix from the element and its descendants.
    /// </param>
    /// <remarks>
    /// The choice matters for an element below another element only; the first element of a tree has no parent to inherit from.
    /// It models <c>inherit-namespaces="no"</c> of XSLT 2.0 section 5.7.1.
    /// </remarks>
    public void StartElement(XmlName name, XmlPosition position, bool inheritNamespaces)
    {
        FlushTag();
        _inheritNamespaces = inheritNamespaces;
        _tagPosition = position;
        var row = AddRow(XmlNodeKind.Element, Parent(), name, position);
        _documentElementSeen |= _depth == 1 && KindOf(_open[0]) == XmlNodeKind.Document;
        _lastAttribute = XmlTree.NoNode;
        Push(row);
        _declared.Clear();
        _inTag = true;
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        if (!_inTag)
        {
            // A rootless tree may consist of one namespace node.
            if (_depth == 0 && _rows.Count == 0)
            {
                _ = AddRow(XmlNodeKind.Namespace, XmlTree.NoNode, new XmlName(default, prefix, uri), default);
                return;
            }

            throw new InvalidOperationException("Namespace declarations belong to a start tag, before its attributes.");
        }

        _declared.Append(new NamespaceBinding(prefix, uri));
        _lastAttribute = XmlTree.NoNode;
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        FlushTag();
        if (_depth == 0 && _rows.Count == 0)
        {
            // A rootless tree may consist of one attribute node.
            _lastAttribute = AddRow(XmlNodeKind.Attribute, XmlTree.NoNode, name, default);
            _other.Append(value);
            return;
        }

        if (_depth == 0 || KindOf(_open[_depth - 1]) != XmlNodeKind.Element)
        {
            throw new InvalidOperationException("Attributes belong to an open element.");
        }

        _lastAttribute = AddRow(XmlNodeKind.Attribute, Parent(), name, default);
        _other.Append(value);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The declared type and the specified flag of the attribute that was reported last are kept for the tree; the facts of a
    /// namespace declaration are ignored, because a namespace declaration is no attribute node. An attribute that no
    /// definition covers and that the document specified has no facts to keep.
    /// </remarks>
    public void AttributeInfo(in ValidationAttributeInfo attribute)
    {
        if (_lastAttribute == XmlTree.NoNode || (attribute.DeclaredType is null && attribute.IsSpecified))
        {
            return;
        }

        _factRows.Append(_lastAttribute);
        _factValues.Append(XmlDocumentTree.EncodeFacts(attribute.DeclaredType, attribute.IsSpecified));
    }

    /// <inheritdoc />
    public void EndAttributes() => FlushTag();

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        FlushTag();
        _openText = XmlTree.NoNode;
        if (_depth == 0 || KindOf(_open[_depth - 1]) != XmlNodeKind.Element)
        {
            throw new InvalidOperationException("EndElement requires an open element.");
        }

        _depth--;
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        FlushTag();
        if (text.IsEmpty)
        {
            return;
        }

        if (_openText == XmlTree.NoNode)
        {
            _openText = AddRow(XmlNodeKind.Text, Parent(), default, default);
        }

        _text.Append(text);
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text)
    {
        FlushTag();
        _openText = XmlTree.NoNode;
        _ = AddRow(XmlNodeKind.Comment, Parent(), default, default);
        _other.Append(text);
    }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        FlushTag();
        _openText = XmlTree.NoNode;
        _ = AddRow(XmlNodeKind.ProcessingInstruction, Parent(), new XmlName(default, target, default), default);
        _other.Append(data);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The XDM has no document type node, so the event adds nothing unless <see cref="PreserveDtdNodes"/> is set. Then it adds a
    /// <see cref="XmlNodeKind.DocumentType"/> node below the document node.
    /// </remarks>
    /// <exception cref="InvalidOperationException">With <see cref="PreserveDtdNodes"/>: there is no open document node, the document element started already, or the tree has a document type node.</exception>
    public void Doctype(in XmlDoctypeInfo doctype)
    {
        if (!PreserveDtdNodes)
        {
            return;
        }

        if (_depth != 1 || KindOf(_open[0]) != XmlNodeKind.Document || _documentElementSeen)
        {
            throw new InvalidOperationException(
                "The document type belongs directly below the document node, before the document element."
            );
        }

        if (_doctypeRow != XmlTree.NoNode)
        {
            throw new InvalidOperationException("A tree holds one document type node.");
        }

        _doctypeRow = AddRow(
            XmlNodeKind.DocumentType,
            Parent(),
            new XmlName(default, _nameTable.Intern(doctype.Name.ToString()), default),
            default
        );
        _other.Append(doctype.InternalSubset);
        _doctypePublicId = doctype.PublicId.IsEmpty ? null : doctype.PublicId.ToString();
        _doctypeSystemId = doctype.SystemId.IsEmpty ? null : doctype.SystemId.ToString();
        _hasMarkup = true;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Adds an <see cref="XmlNodeKind.EntityReference"/> node that holds the events up to <see cref="EndEntityReference"/> when
    /// <see cref="PreserveDtdNodes"/> is set; otherwise the reference is transparent and the expansion is plain content.
    /// </remarks>
    /// <exception cref="InvalidOperationException">With <see cref="PreserveDtdNodes"/>: no element or entity reference is open.</exception>
    public void StartEntityReference(XmlSymbol name)
    {
        FlushTag();
        if (!PreserveDtdNodes)
        {
            return;
        }

        if (_depth == 0 || KindOf(_open[_depth - 1]) is not (XmlNodeKind.Element or XmlNodeKind.EntityReference))
        {
            throw new InvalidOperationException("An entity reference belongs inside an element.");
        }

        Push(AddRow(XmlNodeKind.EntityReference, Parent(), new XmlName(default, name, default), default));
        _hasMarkup = true;
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">With <see cref="PreserveDtdNodes"/>: no entity reference is open.</exception>
    public void EndEntityReference(XmlSymbol name)
    {
        FlushTag();
        if (!PreserveDtdNodes)
        {
            return;
        }

        if (_depth == 0 || KindOf(_open[_depth - 1]) != XmlNodeKind.EntityReference)
        {
            throw new InvalidOperationException("EndEntityReference requires an open entity reference.");
        }

        _openText = XmlTree.NoNode;
        _depth--;
    }

    /// <inheritdoc />
    public void DoctypeDeclarations(IDtdDeclarations declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);

        foreach (var notation in declarations.Notations.Values)
        {
            _notations.Add(notation);
        }

        foreach (var entity in declarations.GeneralEntities.Values)
        {
            if (entity is { NotationName: { } notationName, SystemId: { } systemId })
            {
                _unparsedEntities.Add(new XmlUnparsedEntity(entity.Name, systemId, entity.PublicId, notationName));
            }
        }
    }

    /// <summary>Finishes the tree, freezes an owned name table, and resets the builder for the next tree.</summary>
    /// <returns>The immutable tree.</returns>
    /// <exception cref="InvalidOperationException">No node was built, or an element is still open.</exception>
    /// <remarks>A failed call does not reset the builder; discard it or finish the open nodes and call again.</remarks>
    public XmlDocumentTree Complete()
    {
        FlushTag();
        var count = _rows.Count;
        if (count == 0)
        {
            throw new InvalidOperationException("The tree has no nodes.");
        }

        if (_depth > 1 || (_depth == 1 && KindOf(_open[0]) != XmlNodeKind.Document))
        {
            throw new InvalidOperationException("The tree has an open element.");
        }

        var kinds = _rows.Kinds.AsSpan(0, count).ToArray();
        var parents = _rows.Parents.AsSpan(0, count).ToArray();
        var (ends, firstChildren, firstAttributes, textStarts, otherStarts) = Link(
            kinds,
            parents,
            _rows.Starts.AsSpan(0, count),
            _text.Length,
            _other.Length
        );

        var tree = new XmlDocumentTree(
            _nameTable,
            kinds,
            parents,
            ends,
            firstChildren,
            firstAttributes,
            _rows.Names.AsSpan(0, count).ToArray(),
            textStarts,
            otherStarts,
            _text.WrittenSpan.ToArray(),
            _other.WrittenSpan.ToArray(),
            _trackPositions ? _positions.WrittenSpan.ToArray() : null,
            _trackPositions ? _positionRows.WrittenSpan.ToArray() : null,
            _documentUri,
            _ids,
            Facts(count),
            [.. _unparsedEntities],
            [.. _notations],
            [.. _parsedEntityNames],
            _entityBases.Count == 0 ? null : [.. _entityBases],
            BaseUriString,
            _version,
            _doctypeRow,
            _doctypePublicId,
            _doctypeSystemId,
            _hasMarkup
        );

        if (_ownsNames)
        {
            _nameTable.Freeze();
            _nameTable = CreateOwnedTable();
        }

        Reset();
        return tree;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _rows.Dispose();
        _positions.Dispose();
        _positionRows.Dispose();
        _text.Dispose();
        _other.Dispose();
        _factRows.Dispose();
        _factValues.Dispose();
        _declared.Dispose();
        _scope.Dispose();
    }

    // Derives the subtree ends, the first child and attribute rows, and the text and other starts of every row; rows follow
    // document order, so every descendant has a larger index than its ancestors. A row that holds no value of a column starts
    // where the next row that holds one starts, because nothing is appended between two such rows; the last one ends at the total.
    private static (int[] Ends, int[] FirstChildren, int[] FirstAttributes, int[] TextStarts, int[] OtherStarts) Link(
        byte[] kinds,
        int[] parents,
        ReadOnlySpan<int> starts,
        int textLength,
        int otherLength
    )
    {
        var count = kinds.Length;
        var ends = new int[count];
        var firstChildren = new int[count];
        var firstAttributes = new int[count];
        var textStarts = new int[count + 1];
        var otherStarts = new int[count + 1];
        firstChildren.AsSpan().Fill(XmlTree.NoNode);
        firstAttributes.AsSpan().Fill(XmlTree.NoNode);
        textStarts[count] = textLength;
        otherStarts[count] = otherLength;

        // A row that has descendants was raised by the first of them already; the others end right after themselves.
        var nextText = textLength;
        var nextOther = otherLength;
        for (var i = count - 1; i >= 0; i--)
        {
            var end = ends[i];
            if (end == 0)
            {
                end = ends[i] = i + 1;
            }

            var parent = parents[i];
            if (parent >= 0 && end > ends[parent])
            {
                ends[parent] = end;
            }

            switch ((XmlNodeKind)(kinds[i] & XmlDocumentTree.KindMask))
            {
                case XmlNodeKind.Text:
                    nextText = starts[i];
                    break;
                case XmlNodeKind.Attribute
                or XmlNodeKind.Comment
                or XmlNodeKind.ProcessingInstruction
                or XmlNodeKind.DocumentType:
                    nextOther = starts[i];
                    break;
            }

            textStarts[i] = nextText;
            otherStarts[i] = nextOther;
        }

        for (var i = 0; i < count; i++)
        {
            var parent = parents[i];
            if (parent < 0)
            {
                continue;
            }

            switch ((XmlNodeKind)(kinds[i] & XmlDocumentTree.KindMask))
            {
                case XmlNodeKind.Namespace:
                    break;
                case XmlNodeKind.Attribute:
                    if (firstAttributes[parent] == XmlTree.NoNode)
                    {
                        firstAttributes[parent] = i;
                    }

                    break;
                default:
                    if (firstChildren[parent] == XmlTree.NoNode)
                    {
                        firstChildren[parent] = i;
                    }

                    break;
            }
        }

        return (ends, firstChildren, firstAttributes, textStarts, otherStarts);
    }

    // One byte per row, written for the attribute rows that carry facts; null when no row does.
    private byte[]? Facts(int count)
    {
        if (_factRows.Length == 0)
        {
            return null;
        }

        var facts = new byte[count];
        var rows = _factRows.WrittenSpan;
        var values = _factValues.WrittenSpan;
        for (var i = 0; i < rows.Length; i++)
        {
            facts[rows[i]] = values[i];
        }

        return facts;
    }

    private static SpanInterningNameTable CreateOwnedTable() =>
        new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);

    private XmlNodeKind KindOf(int row) => (XmlNodeKind)(_rows.Kinds[row] & XmlDocumentTree.KindMask);

    private int Parent() => _depth == 0 ? XmlTree.NoNode : _open[_depth - 1];

    private void Push(int row)
    {
        if (_depth == _open.Length)
        {
            Array.Resize(ref _open, _depth * 2);
        }

        _open[_depth++] = row;
    }

    private int AddRow(XmlNodeKind kind, int parent, XmlName name, XmlPosition position)
    {
        if (kind != XmlNodeKind.Text)
        {
            _openText = XmlTree.NoNode;
        }

        var index = _rows.Count;
        if (index > 0 && KindOf(0) is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
        {
            throw new InvalidOperationException("A tree with an attribute or namespace root holds no other node.");
        }

        if (EntityBaseUri is { } source)
        {
            TrackEntityBase(index, source());
        }

        _rows.Add(kind, parent, name, kind == XmlNodeKind.Text ? _text.Length : _other.Length);
        // Only an element has a position, so the positions are kept for the element rows alone.
        if (_trackPositions && kind == XmlNodeKind.Element)
        {
            _positions.Append(position);
            _positionRows.Append(index);
        }

        return index;
    }

    private void TrackEntityBase(int index, string? current)
    {
        if (!_baseSeen)
        {
            _baseSeen = true;
            _documentBase = _currentBase = current;
            return;
        }

        if (string.Equals(current, _currentBase, StringComparison.Ordinal))
        {
            return;
        }

        _currentBase = current;
        _entityBases.Add((index, string.Equals(current, _documentBase, StringComparison.Ordinal) ? null : current));
    }

    // Materializes the in-scope namespace nodes of the element whose start tag is open, once, before its first attribute.
    // An element below another element that declares nothing adds no rows: it shares the rows of its nearest owning ancestor.
    private void FlushTag()
    {
        if (!_inTag)
        {
            return;
        }

        _inTag = false;
        var element = _open[_depth - 1];
        var parent = _rows.Parents[element];
        while (parent >= 0 && KindOf(parent) == XmlNodeKind.EntityReference)
        {
            parent = _rows.Parents[parent];
        }

        var declared = _declared.WrittenSpan;
        var inside = parent >= 0 && KindOf(parent) == XmlNodeKind.Element;
        if (inside && declared.Length == 0 && _inheritNamespaces)
        {
            return;
        }

        // The first element of a tree owns its scope even when it is empty; so does every element that declares or undeclares.
        var owner = parent;
        if (inside && _inheritNamespaces)
        {
            var kinds = _rows.Kinds.AsSpan(0, _rows.Count);
            var parents = _rows.Parents.AsSpan(0, _rows.Count);
            while ((kinds[owner] & XmlDocumentTree.OwnerFlag) == 0)
            {
                owner = parents[owner];
            }

            // A redeclaration of what is in scope already changes nothing: the element shares the rows of its owner.
            if (IsRedundant(declared, owner))
            {
                return;
            }
        }

        _rows.Kinds[element] |= XmlDocumentTree.OwnerFlag;

        _scope.Clear();
        if (inside && _inheritNamespaces)
        {
            var kinds = _rows.Kinds.AsSpan(0, _rows.Count);
            var parents = _rows.Parents.AsSpan(0, _rows.Count);
            var names = _rows.Names.AsSpan(0, _rows.Count);
            for (
                var row = owner + 1;
                row < kinds.Length && (XmlNodeKind)kinds[row] == XmlNodeKind.Namespace && parents[row] == owner;
                row++
            )
            {
                var inherited = new NamespaceBinding(names[row].Local, names[row].NamespaceUri);
                if (!IsRedeclared(declared, inherited.Prefix))
                {
                    _scope.Append(inherited);
                }
            }
        }

        for (var i = 0; i < declared.Length; i++)
        {
            // An empty URI undeclares a prefix (Namespaces in XML 1.0 section 6.2); it creates no namespace node.
            if (!declared[i].Uri.IsEmpty)
            {
                _scope.Append(declared[i]);
            }
        }

        var scope = _scope.WrittenSpan;
        if (scope.Length > MaxNamespaceRows - _namespaceRows)
        {
            // Every element that declares a namespace copies the inherited set, so the rows are charged like nodes.
            throw new XmlParseException(new XmlDiagnostic(XmlErrorCodes.XML1108, _tagPosition));
        }

        _namespaceRows += scope.Length;
        for (var i = 0; i < scope.Length; i++)
        {
            _ = AddRow(XmlNodeKind.Namespace, element, new XmlName(default, scope[i].Prefix, scope[i].Uri), default);
        }
    }

    // True when every declaration binds a prefix to the URI that the rows of the owner give it already.
    private bool IsRedundant(ReadOnlySpan<NamespaceBinding> declared, int owner)
    {
        if (declared.Length == 0)
        {
            return false;
        }

        var kinds = _rows.Kinds.AsSpan(0, _rows.Count);
        var parents = _rows.Parents.AsSpan(0, _rows.Count);
        var names = _rows.Names.AsSpan(0, _rows.Count);
        for (var i = 0; i < declared.Length; i++)
        {
            var found = false;
            for (
                var row = owner + 1;
                !found
                    && row < kinds.Length
                    && (XmlNodeKind)kinds[row] == XmlNodeKind.Namespace
                    && parents[row] == owner;
                row++
            )
            {
                found = names[row].Local == declared[i].Prefix && names[row].NamespaceUri == declared[i].Uri;
            }

            if (!found)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsRedeclared(ReadOnlySpan<NamespaceBinding> declared, XmlSymbol prefix)
    {
        for (var i = 0; i < declared.Length; i++)
        {
            if (declared[i].Prefix == prefix)
            {
                return true;
            }
        }

        return false;
    }

    private void Reset()
    {
        _rows.Clear();
        _positions.Clear();
        _positionRows.Clear();
        _text.Clear();
        _other.Clear();
        _factRows.Clear();
        _factValues.Clear();
        _lastAttribute = XmlTree.NoNode;
        _depth = 0;
        _declared.Clear();
        _scope.Clear();
        _unparsedEntities.Clear();
        _notations.Clear();
        _parsedEntityNames.Clear();
        _entityBases.Clear();
        _baseSeen = false;
        _doctypeRow = XmlTree.NoNode;
        _doctypePublicId = null;
        _doctypeSystemId = null;
        _hasMarkup = false;
        _documentElementSeen = false;
        _version = "1.0";
        _ids = null;
        _openText = XmlTree.NoNode;
        _inTag = false;
        _inheritNamespaces = true;
        _namespaceRows = 0;
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly struct NamespaceBinding(XmlSymbol prefix, XmlSymbol uri)
    {
        public XmlSymbol Prefix { get; } = prefix;

        public XmlSymbol Uri { get; } = uri;
    }
}
