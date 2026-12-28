namespace NetEvolve.Schemas.Xml.Model;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;

/// <summary>
/// The immutable struct-of-arrays arena that backs every tree built by <see cref="XmlTreeBuilder"/>.
/// </summary>
/// <remarks>
/// <para>
/// Rows are stored in document order: an element row is followed by its namespace rows (only an element that declares a
/// namespace, and the first element of a tree, owns any; every other element shares the rows of its nearest owning ancestor),
/// its attribute rows and then its descendants, so the row index is the document-order key and a subtree is the half-open range
/// <c>[index, end)</c>. A tree built without a document node (a fragment) starts with its first top-level node at row 0;
/// <see cref="XmlTree.Document"/> then returns that node.
/// </para>
/// <para>
/// Every array is written once by the builder and never changed afterwards, so any number of threads can read one
/// tree at the same time without synchronization.
/// The two name indexes (elements and attributes by local name) are the only state built later: the first walks that ask for
/// one read the rows, a later walk builds it from the arrays and publishes it with <see cref="Interlocked"/>. Racing threads may
/// each build one, one wins, and the loser's copy is dropped; a published index never changes.
/// </para>
/// <para>
/// Limitation: the implicit <c>xml</c> namespace node of XDM is not materialized; only declared bindings are in scope.
/// </para>
/// </remarks>
public sealed class XmlDocumentTree : XmlTree
{
    private const string XmlNamespaceUri = "http://www.w3.org/XML/1998/namespace";
    private const int NotSpecified = 0x80;

    // The kind column holds the node kind in the low seven bits; the high bit marks an element that owns a namespace scope.
    internal const byte KindMask = 0x7F;
    internal const byte OwnerFlag = 0x80;

    // The walks that ask for the elements of one name before the index is built; the build costs about one walk of the whole tree.
    private const int IndexAfterRequests = 2;

    private readonly byte[] _kinds;
    private readonly int[] _parents;
    private readonly int[] _ends;
    private readonly int[]? _lateAttributes; // first attribute row per row; only for a tree that holds an attribute after content of its element
    private readonly XmlName[] _names;
    private readonly int[] _textStarts; // length + 1; text-buffer offset when the row was appended
    private readonly int[] _otherStarts; // length + 1; value-buffer offset when the row was appended
    private readonly char[] _text;
    private readonly char[] _other;
    private readonly XmlPosition[]? _positions; // one entry per element row, in row order
    private readonly int[]? _positionRows; // the element rows of _positions, ascending
    private readonly string? _documentUri;
    private readonly string? _baseUri;
    private readonly Dictionary<string, int>? _ids;
    private readonly byte[]? _facts;
    private readonly XmlNameTable _nameTable;
    private readonly IReadOnlyList<XmlUnparsedEntity> _unparsedEntities;
    private readonly IReadOnlyList<XmlNotation> _notations;
    private readonly IReadOnlyList<string> _parsedEntityNames;
    private readonly string _version;
    private readonly (int Start, string? Uri)[]? _entityBases; // ascending start rows; a null URI is the document
    private readonly bool _hasXmlBase;
    private readonly bool _hasMarkup; // a document type or an entity reference row exists
    private readonly int _doctypeRow;
    private readonly string? _doctypePublicId;
    private readonly string? _doctypeSystemId;
    private readonly XmlSymbol _xmlBaseLocal;
    private readonly XmlSymbol _xmlNamespace;

    // Published once with Interlocked; the arrays they read never change.
    private XmlNameIndex? _elements;
    private XmlNameIndex? _attributes;
    private int _elementRequests;
    private int _attributeRequests;

    internal XmlDocumentTree(
        XmlNameTable names,
        byte[] kinds,
        int[] parents,
        int[] ends,
        int[]? lateAttributes,
        XmlName[] nodeNames,
        int[] textStarts,
        int[] otherStarts,
        char[] text,
        char[] other,
        XmlPosition[]? positions,
        int[]? positionRows,
        string? documentUri,
        Dictionary<string, int>? ids,
        byte[]? facts,
        XmlUnparsedEntity[] unparsedEntities,
        XmlNotation[] notations,
        string[] parsedEntityNames,
        (int Start, string? Uri)[]? entityBases = null,
        string? baseUri = null,
        string version = "1.0",
        int doctypeRow = XmlTree.NoNode,
        string? doctypePublicId = null,
        string? doctypeSystemId = null,
        bool hasMarkup = false
    )
    {
        _hasMarkup = hasMarkup;
        _doctypeRow = doctypeRow;
        _doctypePublicId = doctypePublicId;
        _doctypeSystemId = doctypeSystemId;
        _baseUri = baseUri;
        _version = version;
        _entityBases = entityBases;
        _nameTable = names;
        _kinds = kinds;
        _parents = parents;
        _ends = ends;
        _lateAttributes = lateAttributes;
        _names = nodeNames;
        _textStarts = textStarts;
        _otherStarts = otherStarts;
        _text = text;
        _other = other;
        _positions = positions;
        _positionRows = positionRows;
        _documentUri = documentUri;
        _ids = ids;
        _facts = facts;
        _unparsedEntities = Array.AsReadOnly(unparsedEntities);
        _notations = Array.AsReadOnly(notations);
        _parsedEntityNames = Array.AsReadOnly(parsedEntityNames);
        _hasXmlBase =
            names.TryGet("base".AsSpan(), out _xmlBaseLocal)
            && names.TryGet(XmlNamespaceUri.AsSpan(), out _xmlNamespace);
    }

    /// <summary>Gets the number of nodes (rows) of this tree, namespace and attribute nodes included; an element without own namespace declarations has no namespace rows, see <see cref="XmlNode.FirstNamespace"/>.</summary>
    public int Count => _kinds.Length;

    /// <inheritdoc />
    public override XmlNameTable Names => _nameTable;

    /// <inheritdoc />
    public override IReadOnlyList<XmlUnparsedEntity> UnparsedEntities => _unparsedEntities;

    /// <inheritdoc />
    public override IReadOnlyList<XmlNotation> Notations => _notations;

    /// <inheritdoc />
    public override IReadOnlyList<string> ParsedEntityNames => _parsedEntityNames;

    /// <inheritdoc />
    public override string Version => _version;

    /// <summary>Gets the source position recorded for a node.</summary>
    /// <param name="index">The node index, see <see cref="XmlNode.Index"/>.</param>
    /// <returns>The start position of an element; <see langword="default"/> for other kinds and for trees built without positions.</returns>
    public XmlPosition GetPosition(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _kinds.Length);

        if (_positions is null || _positionRows is null)
        {
            return default;
        }

        var slot = Array.BinarySearch(_positionRows, index);
        return slot < 0 ? default : _positions[slot];
    }

    // Cursor variant for callers that visit elements in ascending row order: the first call searches, later calls advance.
    // The caller starts with slot = -1 and passes the same variable to every call; the index must be in range.
    internal XmlPosition GetPositionForward(int index, ref int slot)
    {
        var rows = _positionRows;
        if (rows is null || _positions is null)
        {
            return default;
        }

        if (slot < 0)
        {
            slot = Array.BinarySearch(rows, index);
            if (slot < 0)
            {
                slot = ~slot;
            }
        }

        while (slot < rows.Length && rows[slot] < index)
        {
            slot++;
        }

        return slot < rows.Length && rows[slot] == index ? _positions[slot] : default;
    }

    /// <summary>Looks up the element registered for an ID value; the first registration in document order wins.</summary>
    /// <param name="id">The ID value.</param>
    /// <param name="element">The element, or an empty node when no element carries the ID.</param>
    /// <returns><see langword="true"/> when an element was found.</returns>
    public bool TryGetElementById(string id, out XmlNode element)
    {
        ArgumentNullException.ThrowIfNull(id);

        if (_ids is not null && _ids.TryGetValue(id, out var index))
        {
            element = new XmlNode(this, index);
            return true;
        }

        element = default;
        return false;
    }

    /// <summary>Gets the characters of a text node, or the value of an attribute, comment or processing instruction node, without allocating.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The characters.</returns>
    internal ReadOnlySpan<char> GetValueSpan(int index) =>
        KindOf(index) == XmlNodeKind.Text
            ? _text.AsSpan(_textStarts[index], _textStarts[index + 1] - _textStarts[index])
            : _other.AsSpan(_otherStarts[index], _otherStarts[index + 1] - _otherStarts[index]);

    /// <summary>Gets the string value of a node without allocating: the one slice of the text of a document or element, otherwise <see cref="GetValueSpan(int)"/>.</summary>
    /// <param name="index">The node index, not a namespace node.</param>
    /// <returns>The characters of the string value.</returns>
    internal ReadOnlySpan<char> GetStringValueSpan(int index) =>
        KindOf(index) is XmlNodeKind.Document or XmlNodeKind.Element
            ? _text.AsSpan(_textStarts[index], _textStarts[_ends[index]] - _textStarts[index])
            : GetValueSpan(index);

    /// <summary>Gets the namespace URI symbol bound by a namespace node.</summary>
    /// <param name="index">The index of a namespace node.</param>
    /// <returns>The symbol.</returns>
    internal XmlSymbol GetNamespaceUri(int index) => _names[index].NamespaceUri;

    // The facts of an attribute row in one byte: the declared type plus one in the low seven bits (zero for none), and the
    // high bit for an attribute that the document did not specify.
    internal static byte EncodeFacts(DtdAttributeType? type, bool isSpecified) =>
        (byte)((type is { } declared ? (int)declared + 1 : 0) | (isSpecified ? 0 : NotSpecified));

    /// <inheritdoc />
    protected internal override DtdAttributeType? GetAttributeType(int index)
    {
        var declared = _facts is null ? 0 : _facts[index] & ~NotSpecified;
        return declared == 0 ? null : (DtdAttributeType)(declared - 1);
    }

    /// <inheritdoc />
    protected internal override bool GetIsSpecified(int index) => _facts is null || (_facts[index] & NotSpecified) == 0;

    /// <inheritdoc />
    protected internal override XmlNodeKind GetKind(int index) => KindOf(index);

    /// <inheritdoc />
    protected internal override XmlName GetName(int index) =>
        KindOf(index) == XmlNodeKind.Namespace ? new XmlName(default, _names[index].Local, default) : _names[index];

    /// <inheritdoc />
    protected internal override int GetParent(int index) =>
        _hasMarkup ? SkipReferences(_parents[index]) : _parents[index];

    /// <inheritdoc />
    protected internal override int GetFirstChild(int index)
    {
        if (!_hasMarkup)
        {
            return FirstContent(index);
        }

        return IsMarkup(KindOf(index)) ? NoNode : Visible(FirstContent(index), index);
    }

    /// <inheritdoc />
    protected internal override int GetNextSibling(int index)
    {
        var kind = KindOf(index);
        if (kind is XmlNodeKind.Attribute or XmlNodeKind.Namespace)
        {
            return NoNode;
        }

        if (!_hasMarkup)
        {
            return InterchangeNext(index);
        }

        return IsMarkup(kind) ? NoNode : Visible(_ends[index], SkipReferences(_parents[index]));
    }

    /// <inheritdoc />
    protected internal override int GetFirstInterchangeChild(int index) => FirstContent(index);

    /// <inheritdoc />
    protected internal override int GetNextInterchangeSibling(int index) =>
        KindOf(index) is XmlNodeKind.Attribute or XmlNodeKind.Namespace ? NoNode : InterchangeNext(index);

    /// <inheritdoc />
    protected internal override int GetInterchangeParent(int index) => _parents[index];

    /// <inheritdoc />
    protected internal override string? GetPublicId(int index) => index == _doctypeRow ? _doctypePublicId : null;

    /// <inheritdoc />
    protected internal override string? GetSystemId(int index) => index == _doctypeRow ? _doctypeSystemId : null;

    // The first row after the namespace rows of a row: an element owns them directly behind its own row.
    private int AfterNamespaces(int index)
    {
        var row = index + 1;
        if ((_kinds[index] & OwnerFlag) != 0)
        {
            while (row < _kinds.Length && KindOf(row) == XmlNodeKind.Namespace && _parents[row] == index)
            {
                row++;
            }
        }

        return row;
    }

    // The first row below a row that is not a namespace or attribute row of it. Rows follow document order, so the rows
    // of a subtree are [index, _ends[index]) and the namespace and attribute rows of an element lead its content.
    private int FirstContent(int index)
    {
        var end = _ends[index];
        if (index + 1 >= end)
        {
            return NoNode;
        }

        var row = AfterNamespaces(index);
        while (row < end && KindOf(row) == XmlNodeKind.Attribute && _parents[row] == index)
        {
            row++;
        }

        return row < end ? row : NoNode;
    }

    private int InterchangeNext(int index)
    {
        var next = _ends[index];
        return next < _kinds.Length && _parents[next] == _parents[index] ? next : NoNode;
    }

    private static bool IsMarkup(XmlNodeKind kind) => kind is XmlNodeKind.DocumentType or XmlNodeKind.EntityReference;

    // The nearest ancestor row that is not an entity reference: the parent in the Data Model view.
    private int SkipReferences(int row)
    {
        while (row >= 0 && KindOf(row) == XmlNodeKind.EntityReference)
        {
            row = _parents[row];
        }

        return row;
    }

    // The first node of the Data Model view at or after a row that has the given visible parent: a document type row is skipped
    // with its range, an entity reference row is entered, so its expansion reads as content of the parent.
    private int Visible(int row, int visibleParent)
    {
        while (row >= 0 && row < _kinds.Length && SkipReferences(_parents[row]) == visibleParent)
        {
            switch (KindOf(row))
            {
                case XmlNodeKind.EntityReference:
                    row++;
                    break;
                case XmlNodeKind.DocumentType:
                    row = _ends[row];
                    break;
                default:
                    return row;
            }
        }

        return NoNode;
    }

    /// <summary>Gets a value indicating whether a document type or an entity reference row exists, which the sibling links skip.</summary>
    internal bool HasMarkup => _hasMarkup;

    /// <summary>Finds the first child element at or after a child row that has a local name, reading the columns directly.</summary>
    /// <param name="row">A child row of an element or document; for a tree without markup rows only.</param>
    /// <param name="local">The local name symbol.</param>
    /// <returns>The row of the element, or <see cref="XmlTree.NoNode"/> when no later sibling has the name.</returns>
    internal int FindChildElement(int row, XmlSymbol local)
    {
        var parent = _parents[row];
        while (true)
        {
            if ((_kinds[row] & KindMask) == (byte)XmlNodeKind.Element && _names[row].Local == local)
            {
                return row;
            }

            row = _ends[row];
            if ((uint)row >= (uint)_kinds.Length || _parents[row] != parent)
            {
                return NoNode;
            }
        }
    }

    /// <summary>Gets the first row after the subtree of a node.</summary>
    /// <param name="index">The node index.</param>
    /// <returns>The row after the last descendant, attribute, and namespace row of the node.</returns>
    internal int GetEnd(int index) => _ends[index];

    /// <summary>Gets the index of the elements by local name, once enough walks asked for it to pay for building it.</summary>
    /// <returns>The index, or <see langword="null"/> while the walks still read the rows themselves.</returns>
    internal XmlNameIndex? GetElementIndex() => GetIndex(ref _elements, ref _elementRequests, XmlNodeKind.Element);

    /// <summary>Gets the index of the attributes by local name, once enough walks asked for it to pay for building it.</summary>
    /// <returns>The index, or <see langword="null"/> while the walks still read the rows themselves.</returns>
    internal XmlNameIndex? GetAttributeIndex() =>
        GetIndex(ref _attributes, ref _attributeRequests, XmlNodeKind.Attribute);

    private XmlNameIndex? GetIndex(ref XmlNameIndex? field, ref int requests, XmlNodeKind kind)
    {
        var index = Volatile.Read(ref field);
        if (index is not null)
        {
            return index;
        }

        if (Interlocked.Increment(ref requests) <= IndexAfterRequests)
        {
            return null;
        }

        index = XmlNameIndex.Build(_kinds, _names, kind);
        return Interlocked.CompareExchange(ref field, index, null) ?? index;
    }

    /// <inheritdoc />
    protected internal override int GetFirstAttribute(int index)
    {
        if (_lateAttributes is { } late)
        {
            return late[index];
        }

        var row = AfterNamespaces(index);
        return row < _kinds.Length && KindOf(row) == XmlNodeKind.Attribute && _parents[row] == index ? row : NoNode;
    }

    /// <inheritdoc />
    protected internal override int GetNextAttribute(int index) => Adjacent(index, XmlNodeKind.Attribute);

    /// <inheritdoc />
    protected internal override int GetFirstNamespace(int index)
    {
        if (KindOf(index) != XmlNodeKind.Element)
        {
            return NoNode;
        }

        // The first element of a tree always owns a scope, so the walk ends at the latest there.
        var owner = index;
        while (!IsNamespaceOwner(owner))
        {
            owner = _parents[owner];
        }

        return AdjacentOf(owner, owner + 1, XmlNodeKind.Namespace);
    }

    /// <summary>Tells whether an element row owns namespace rows, or the empty scope that an undeclaration leaves; any other element has the scope of its parent.</summary>
    /// <param name="index">The index of an element.</param>
    /// <returns><see langword="true"/> for an owner.</returns>
    internal bool IsNamespaceOwner(int index) => (_kinds[index] & OwnerFlag) != 0;

    /// <inheritdoc />
    protected internal override int GetNextNamespace(int index) => Adjacent(index, XmlNodeKind.Namespace);

    /// <inheritdoc />
    protected internal override string GetStringValue(int index)
    {
        switch (KindOf(index))
        {
            case XmlNodeKind.Document:
            case XmlNodeKind.Element:
                return new string(_text, _textStarts[index], _textStarts[_ends[index]] - _textStarts[index]);
            case XmlNodeKind.Text:
                return new string(_text, _textStarts[index], _textStarts[index + 1] - _textStarts[index]);
            case XmlNodeKind.Namespace:
                return _nameTable.GetString(_names[index].NamespaceUri);
            case XmlNodeKind.Attribute:
            case XmlNodeKind.Comment:
            case XmlNodeKind.ProcessingInstruction:
            default:
                return new string(_other, _otherStarts[index], _otherStarts[index + 1] - _otherStarts[index]);
        }
    }

    /// <inheritdoc />
    protected internal override bool TryCopyStringValue(int index, Span<char> destination, out int charsWritten)
    {
        if (KindOf(index) == XmlNodeKind.Namespace)
        {
            return base.TryCopyStringValue(index, destination, out charsWritten);
        }

        var value = GetStringValueSpan(index);
        if (value.Length > destination.Length)
        {
            charsWritten = 0;
            return false;
        }

        value.CopyTo(destination);
        charsWritten = value.Length;
        return true;
    }

    /// <inheritdoc />
    protected internal override Uri? GetBaseUri(int index) => ViewOf(GetBaseUriString(index));

    /// <inheritdoc />
    internal override string? GetBaseUriString(int index)
    {
        // Namespace, attribute, text, comment and processing instruction nodes take the base URI of their parent.
        // The base URI of the top node of an external entity is the URI of the entity (XML 1.0 section 4.2.2); the walk ends there.
        List<string>? chain = null;
        var result = _documentUri ?? _baseUri;
        for (var current = index; current >= 0; current = _parents[current])
        {
            if (KindOf(current) == XmlNodeKind.Element && FindXmlBase(current) is { } value)
            {
                (chain ??= []).Add(value);
                if (UriReference.IsAbsolute(value))
                {
                    break;
                }
            }

            if (
                EntityBaseOf(current) is { } entity
                && (_parents[current] < 0 || EntityBaseOf(_parents[current]) != entity)
            )
            {
                result = entity;
                break;
            }
        }

        if (chain is not null)
        {
            for (var i = chain.Count - 1; i >= 0; i--)
            {
                result = Resolve(result, chain[i]);
            }
        }

        return result;
    }

    // The base URI of the external entity that the row comes from, null for a row of the document itself.
    private string? EntityBaseOf(int row)
    {
        if (_entityBases is not { } ranges)
        {
            return null;
        }

        var low = 0;
        var high = ranges.Length - 1;
        string? found = null;
        while (low <= high)
        {
            var mid = (low + high) >>> 1;
            if (ranges[mid].Start <= row)
            {
                found = ranges[mid].Uri;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return found;
    }

    // The Uri view of an identifier; null when the runtime cannot hold it as a Uri.
    internal static Uri? ViewOf(string? identifier) =>
        identifier is not null && Uri.TryCreate(identifier, UriKind.RelativeOrAbsolute, out var uri) ? uri : null;

    /// <inheritdoc />
    protected internal override Uri? GetDocumentUri(int index) => ViewOf(_documentUri);

    /// <inheritdoc />
    internal override string? GetDocumentUriString(int index) => _documentUri;

    /// <inheritdoc />
    protected internal override int CompareDocumentOrder(int first, int second) => first.CompareTo(second);

    // Resolved with RFC 3986 (UriReference), not with System.Uri, whose result depends on the runtime; a base that cannot be used is kept.
    private static string? Resolve(string? baseUri, string value)
    {
        if (UriReference.IsAbsolute(value))
        {
            // A value that starts with a scheme is kept as written, also when System.Uri rejects it (a backslash, an unbalanced bracket):
            // Functions and Operators 1.0, 14.5 allow the value unchanged or the empty sequence, never the base of the parent.
            return value;
        }

        if (!UriReference.IsAbsolute(baseUri))
        {
            return baseUri;
        }

        var resolved = UriReference.Resolve(value, baseUri).Uri;
        if (resolved is null && EscapeStrayPercents(value) is { } escaped)
        {
            // A percent sign that starts no escape ("%gg") is escaped as "%25", as an escape of a disallowed character would be (Functions and Operators 1.0, 14.5).
            resolved = UriReference.Resolve(escaped, baseUri).Uri;
        }

        return resolved ?? baseUri;
    }

    // The value with every percent sign that is not followed by two hexadecimal digits written as "%25"; null when there is none.
    private static string? EscapeStrayPercents(string value)
    {
        StringBuilder? builder = null;
        for (var i = 0; i < value.Length; i++)
        {
            var stray = value[i] == '%' && !(i + 2 < value.Length && IsHex(value[i + 1]) && IsHex(value[i + 2]));
            if (stray && builder is null)
            {
                builder = new StringBuilder(value, 0, i, value.Length + 8);
            }

            if (stray)
            {
                _ = builder!.Append("%25");
            }
            else
            {
                _ = builder?.Append(value[i]);
            }
        }

        return builder?.ToString();
    }

    private static bool IsHex(char c) => c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private XmlNodeKind KindOf(int index) => (XmlNodeKind)(_kinds[index] & KindMask);

    private int Adjacent(int index, XmlNodeKind kind) =>
        KindOf(index) == kind ? AdjacentOf(_parents[index], index + 1, kind) : NoNode;

    private int AdjacentOf(int parent, int candidate, XmlNodeKind kind) =>
        candidate < _kinds.Length && KindOf(candidate) == kind && _parents[candidate] == parent ? candidate : NoNode;

    private string? FindXmlBase(int element)
    {
        if (!_hasXmlBase)
        {
            return null;
        }

        for (var attribute = GetFirstAttribute(element); attribute != NoNode; attribute = GetNextAttribute(attribute))
        {
            var name = _names[attribute];
            if (name.Local == _xmlBaseLocal && name.NamespaceUri == _xmlNamespace)
            {
                return GetStringValue(attribute);
            }
        }

        return null;
    }
}
