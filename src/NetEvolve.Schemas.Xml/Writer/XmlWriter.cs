namespace NetEvolve.Schemas.Xml.Writer;

using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.CharClasses;

/// <summary>
/// Writes the events of the sink contract as well-formed XML 1.0: to an <see cref="IBufferWriter{T}"/> of characters or
/// bytes on the span path, or to a <see cref="Stream"/> through <see cref="FlushAsync"/>.
/// </summary>
/// <remarks>
/// <para>
/// A start tag is written when its <see cref="EndAttributes"/> arrives, after namespace declaration fixup: a missing
/// declaration is added, a prefix bound to another URI in scope is replaced by an existing prefix of the URI or by a
/// fresh <c>ns1</c>, <c>ns2</c>, ... prefix issued into <see cref="Names"/>, and a declaration that repeats an in-scope
/// binding is left out. An invalid event throws <see cref="XmlWriteException"/> before anything is written for it; after
/// an exception from <see cref="EndAttributes"/> the writer must not be used further.
/// </para>
/// <para>
/// Limitations: XML 1.0 and, with a 1.1 declaration, XML 1.1 (see below); output encodings are UTF-8 and UTF-16 little endian (with a byte order mark written by
/// <see cref="StartDocument"/>). The writer encodes into the destination only at <see cref="EndDocument"/>, <see cref="FlushAsync"/> or <see cref="Dispose"/>. The stream path buffers in memory and writes only in <see cref="FlushAsync"/>; the
/// stream itself is neither flushed nor closed. The writer does not check that a document type declaration names the
/// root element, and it does not check namespace-reserved URIs other than the <c>xml</c> and <c>xmlns</c> prefixes.
/// </para>
/// <para>
/// With a 1.1 declaration, restricted characters, U+0085, U+2028 and carriage return in text and attribute values are
/// written as character references. The same characters in a comment, a processing instruction, a document type
/// declaration or a namespace URI, and restricted characters in a CDATA section, throw <see cref="XmlWriteException"/>
/// with <c>XML0002</c>, because no reference can carry them. Canonical output and output without a declaration keep the
/// XML 1.0 rules, and the writer never infers 1.1 from content.
/// </para>
/// <para>
/// Canonical output (<see cref="XmlWriterOptions.Canonical"/>) is a documented subset of the canonical form of the W3C XML
/// Conformance Test Suite, because the normative text of that form is not available: UTF-8 output; XML declaration and
/// document type declaration removed; attributes, including <c>xmlns</c> declarations, sorted by code point of their
/// qualified name; CDATA sections and references written as their characters; empty elements as start and end tag; double
/// quotes as delimiters; <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c> and the quote escaped in attribute values together with
/// <c>&amp;#9;</c>, <c>&amp;#10;</c>, <c>&amp;#13;</c>; <c>&amp;#13;</c> in text; comments and processing instructions
/// kept. Output of the real suite can differ in details this subset does not cover.
/// </para>
/// <para>
/// W3C canonicalization (<see cref="XmlWriterOptions.Canonicalization"/>) writes Canonical XML 1.0, Canonical XML 1.1 or
/// Exclusive XML Canonicalization 1.0 of the whole document, with or without comments. It always produces UTF-8 without
/// a byte order mark; namespace declarations precede the attributes, which are sorted by namespace URI and local name.
/// Canonicalization of document subsets is available through <see cref="XmlSubsetCanonicalizer"/>. Canonical XML 1.1 equals 1.0 for whole documents.
/// </para>
/// </remarks>
public sealed partial class XmlWriter : IXmlSink, IDisposable
{
    private readonly IBufferWriter<char> _output;
    private readonly XmlNameTable _names;
    private readonly bool _canonical;
    private readonly bool _omitDeclaration;
    private readonly bool _c14n;
    private readonly bool _c14nComments;
    private readonly bool _exclusive;
    private readonly XmlSymbol[] _inclusivePrefixes = [];
    private readonly CharToByteWriter? _adapter;
    private readonly bool _utf16;
    private readonly StreamBuffer? _stream;
    private readonly PooledBuffer<char> _chars = new();

    private Entry[] _entries = new Entry[8];
    private int _entryCount;
    private Frame[] _open = new Frame[16];
    private byte[] _symbolFlags = [];
    private int _depth;
    private Binding[] _bindings = new Binding[16];
    private int _bindCount;
    private Binding[] _rendered = new Binding[16];
    private int _renderCount;
    private XmlName _pending;
    private bool _inTag;
    private bool _tagOpen;
    private bool _rootSeen;
    private bool _started;
    private bool _doctypeSeen;
    private bool _xml11;

    /// <summary>Initializes a new instance of the <see cref="XmlWriter"/> class that writes characters.</summary>
    /// <param name="output">The destination.</param>
    /// <param name="names">The table that resolves the symbols of the events; the writer issues generated prefixes into it.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlWriterOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> or <paramref name="names"/> is <see langword="null"/>.</exception>
    public XmlWriter(IBufferWriter<char> output, XmlNameTable names, XmlWriterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(names);
        _output = output;
        _names = names;
        var effective = options ?? XmlWriterOptions.Default;
        var method = effective.Canonicalization;
        _c14n = method != XmlCanonicalizationMethod.None;
        _c14nComments =
            method
                is XmlCanonicalizationMethod.Xml10WithComments
                    or XmlCanonicalizationMethod.Xml11WithComments
                    or XmlCanonicalizationMethod.Exclusive10WithComments;
        _exclusive =
            method is XmlCanonicalizationMethod.Exclusive10 or XmlCanonicalizationMethod.Exclusive10WithComments;
        _canonical = effective.Canonical || _c14n;
        _omitDeclaration = _canonical || effective.OmitXmlDeclaration;
        if (_exclusive && effective.InclusiveNamespacePrefixes.Count > 0)
        {
            var symbols = new List<XmlSymbol>();
            foreach (var prefix in effective.InclusiveNamespacePrefixes)
            {
                if (prefix is not "xml")
                {
                    symbols.Add(prefix is "#default" or "" ? default : InternChecked(prefix));
                }
            }

            _inclusivePrefixes = [.. symbols];
        }
    }

    /// <summary>Initializes a new instance of the <see cref="XmlWriter"/> class that writes UTF-8 or UTF-16 bytes.</summary>
    /// <param name="output">The destination.</param>
    /// <param name="names">The table that resolves the symbols of the events; the writer issues generated prefixes into it.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlWriterOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="output"/> or <paramref name="names"/> is <see langword="null"/>.</exception>
    public XmlWriter(IBufferWriter<byte> output, XmlNameTable names, XmlWriterOptions? options = null)
        : this(new CharToByteWriter(output, IsUtf16(options)), names, options) { }

    /// <summary>Initializes a new instance of the <see cref="XmlWriter"/> class that writes bytes to a stream with <see cref="FlushAsync"/>.</summary>
    /// <param name="stream">The destination; it is only written asynchronously.</param>
    /// <param name="names">The table that resolves the symbols of the events; the writer issues generated prefixes into it.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlWriterOptions.Default"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="names"/> is <see langword="null"/>.</exception>
    public XmlWriter(Stream stream, XmlNameTable names, XmlWriterOptions? options = null)
        : this(new StreamBuffer(stream), names, options) { }

    private XmlWriter(StreamBuffer buffer, XmlNameTable names, XmlWriterOptions? options)
        : this(new CharToByteWriter(buffer, IsUtf16(options)), names, options) => _stream = buffer;

    private XmlWriter(CharToByteWriter adapter, XmlNameTable names, XmlWriterOptions? options)
        : this((IBufferWriter<char>)adapter, names, options)
    {
        _adapter = adapter;
        _utf16 = IsUtf16(options);
    }

    /// <inheritdoc />
    public XmlNameTable Names => _names;

    /// <summary>Encodes the pending output into the destination and, for a stream, writes the bytes buffered since the last call with one asynchronous write.</summary>
    /// <remarks>Bytes are guaranteed to be visible in the destination only after <see cref="EndDocument"/>, this method or <see cref="Dispose"/>.</remarks>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A task that completes when the stream has accepted the bytes.</returns>
    public Task FlushAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Flush();
        return _stream is null ? Task.CompletedTask : _stream.FlushAsync(cancellationToken);
    }

    // For a caller that writes XML 1.1 content without a declaration of its own (fn:serialize with undeclare-prefixes).
    internal void UseXml11Rules() => _xml11 = true;

    /// <inheritdoc />
    public void StartDocument(in XmlDeclaration declaration)
    {
        var hasDeclaration = !declaration.Version.IsEmpty;
        var version11 = declaration.Version.SequenceEqual("1.1".AsSpan());
        if (hasDeclaration && !version11 && !declaration.Version.SequenceEqual("1.0".AsSpan()))
        {
            throw Error(XmlErrorCodes.XML0010);
        }

        // The declaration must be the very first output and may appear only once.
        if (_started || _inTag || _tagOpen || _rootSeen)
        {
            throw Error(XmlErrorCodes.XML0011);
        }

        _started = true;
        if (_utf16)
        {
            _adapter!.WriteBom();
        }

        if (_omitDeclaration || !hasDeclaration)
        {
            return;
        }

        // The 1.1 rules apply only when a 1.1 declaration is written; without one the reader assumes 1.0.
        _xml11 = version11;
        Put(version11 ? "<?xml version=\"1.1\"" : "<?xml version=\"1.0\"");
        if (_adapter is not null)
        {
            Put(_utf16 ? " encoding=\"UTF-16\"" : " encoding=\"UTF-8\"");
        }

        if (declaration.Standalone is { } standalone)
        {
            Put(standalone ? " standalone=\"yes\"" : " standalone=\"no\"");
        }

        Put("?>");
    }

    /// <inheritdoc />
    public void EndDocument()
    {
        if (_inTag || _depth > 0)
        {
            throw Error(XmlErrorCodes.XML0001);
        }

        if (!_rootSeen)
        {
            throw Error(XmlErrorCodes.XML0012);
        }

        Flush();
    }

    /// <inheritdoc />
    public void StartElement(XmlName name, XmlPosition position)
    {
        NotInTag();
        if (_depth == 0 && _rootSeen)
        {
            throw Error(XmlErrorCodes.XML0012);
        }

        if (!TryGetTag(name, out _))
        {
            ValidateName(name);
        }

        CloseTag();
        _rootSeen = true;
        _pending = name;
        _inTag = true;
        _entryCount = 0;
        _chars.Clear();
    }

    /// <inheritdoc />
    public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
    {
        InTag();
        var p = Str(prefix);
        var u = Str(uri);
        if (p.Length > 0 && !IsNCName(p))
        {
            throw Error(XmlErrorCodes.XML3004);
        }

        // Namespaces in XML, section 3: a document may declare the prefix xml with its own namespace. It is bound everywhere, so nothing is written.
        if (
            string.Equals(p, "xml", StringComparison.Ordinal)
            && string.Equals(u, XmlNamespace, StringComparison.Ordinal)
        )
        {
            return;
        }

        if (p is "xml" or "xmlns")
        {
            throw Error(XmlErrorCodes.XML3002);
        }

        if (p.Length > 0 && u.Length == 0 && !_xml11)
        {
            throw Error(XmlErrorCodes.XML3005);
        }

        CheckChars(u);
        for (var i = 0; i < _entryCount; i++)
        {
            if (_entries[i].IsDecl && _entries[i].Name.Prefix == prefix)
            {
                throw Error(XmlErrorCodes.XML0006);
            }
        }

        AddEntry(new Entry { IsDecl = true, Name = new XmlName(prefix, default, uri) });
    }

    /// <inheritdoc />
    public void Attribute(XmlName name, ReadOnlySpan<char> value)
    {
        InTag();
        ValidateName(name, attribute: true);
        CheckContent(value);
        for (var i = 0; i < _entryCount; i++)
        {
            if (
                !_entries[i].IsDecl
                && _entries[i].Name.Local == name.Local
                && _entries[i].Name.NamespaceUri == name.NamespaceUri
            )
            {
                throw Error(name.NamespaceUri.IsEmpty ? XmlErrorCodes.XML0006 : XmlErrorCodes.XML3003);
            }
        }

        var start = _chars.Length;
        _chars.Append(value);
        AddEntry(
            new Entry
            {
                Name = name,
                ValStart = start,
                ValLen = value.Length,
            }
        );
    }

    /// <inheritdoc />
    public void EndAttributes()
    {
        InTag();
        var mark = _bindCount;
        var count = _entryCount;
        FixDeclarations(count);
        _pending = FixName(_pending, attribute: false, mark);
        for (var i = 0; i < count; i++)
        {
            if (!_entries[i].IsDecl)
            {
                _entries[i].Name = FixName(_entries[i].Name, attribute: true, mark);
            }
        }

        var renderMark = _renderCount;
        if (_exclusive)
        {
            RenderExclusive();
        }

        // Only the canonical sort compares qualified names as text; the tag is written from the symbols.
        if (_canonical)
        {
            BuildQualifiedNames();
            SortEntries();
        }

        WriteStartTag();
        Push(_pending, mark, renderMark);
        _inTag = false;
        _tagOpen = true;
    }

    /// <inheritdoc />
    public void EndElement(XmlName name)
    {
        NotInTag();
        if (_depth == 0)
        {
            throw Error(XmlErrorCodes.XML0005);
        }

        var top = _open[_depth - 1].Name;
        if (top.Local != name.Local || top.NamespaceUri != name.NamespaceUri)
        {
            throw Error(XmlErrorCodes.XML0005);
        }

        _depth--;
        _bindCount = _open[_depth].Mark;
        _renderCount = _open[_depth].RenderMark;
        if (_tagOpen && !_canonical)
        {
            _tagOpen = false;
            Put("/>");
            return;
        }

        CloseTag();
        PutEndTag(top);
    }

    /// <inheritdoc />
    public void Text(ReadOnlySpan<char> text, XmlTextKind kind)
    {
        NotInTag();
        if (text.IsEmpty)
        {
            return;
        }

        CheckContent(text);
        if (_depth == 0)
        {
            throw Error(XmlErrorCodes.XML0018);
        }

        // A CDATA section cannot carry a reference, so a restricted character is an error in it.
        if (_xml11 && kind == XmlTextKind.CData && XmlCharClass.IndexOfRestrictedOrNonChar(text) >= 0)
        {
            throw Error(XmlErrorCodes.XML0002);
        }

        CloseTag();
        if (kind == XmlTextKind.CData && !_canonical && !HasLineEnd(text))
        {
            PutCData(text);
        }
        else
        {
            PutEscaped(text, attribute: false);
        }
    }

    /// <inheritdoc />
    public void Comment(ReadOnlySpan<char> text)
    {
        NotInTag();
        CheckChars(text);
        if (text.IndexOf("--".AsSpan()) >= 0 || (!text.IsEmpty && text[text.Length - 1] == '-'))
        {
            throw Error(XmlErrorCodes.XML0014);
        }

        if (_c14n && !_c14nComments)
        {
            return;
        }

        CloseTag();
        PutLineFeedBefore();
        Put("<!--");
        Put(text);
        Put("-->");
        PutLineFeedAfter();
    }

    /// <inheritdoc />
    public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data)
    {
        NotInTag();
        var t = Str(target);
        if (!IsNCName(t))
        {
            throw Error(XmlErrorCodes.XML3004);
        }

        if (string.Equals(t, "xml", StringComparison.OrdinalIgnoreCase))
        {
            throw Error(XmlErrorCodes.XML0015);
        }

        CheckChars(data);
        if (data.IndexOf("?>".AsSpan()) >= 0)
        {
            throw Error(XmlErrorCodes.XML0011);
        }

        CloseTag();
        PutLineFeedBefore();
        Put("<?");
        Put(t);
        if (!data.IsEmpty)
        {
            Put(' ');
            Put(data);
        }

        Put("?>");
        PutLineFeedAfter();
    }

    /// <inheritdoc />
    public void Doctype(in XmlDoctypeInfo doctype)
    {
        NotInTag();
        if (_canonical)
        {
            return;
        }

        if (_depth > 0 || _rootSeen || _doctypeSeen)
        {
            throw Error(XmlErrorCodes.XML0011);
        }

        if (doctype.Name.IsEmpty || XmlCharClass.NameLength(doctype.Name) != doctype.Name.Length)
        {
            throw Error(XmlErrorCodes.XML3004);
        }

        CheckChars(doctype.PublicId);
        CheckChars(doctype.SystemId);
        CheckChars(doctype.InternalSubset);
        if (HasBothQuotes(doctype.PublicId) || HasBothQuotes(doctype.SystemId))
        {
            throw Error(XmlErrorCodes.XML0011);
        }

        _doctypeSeen = true;
        _started = true;
        WriteDoctype(doctype);
    }

    /// <summary>Releases the buffers of the writer.</summary>
    public void Dispose()
    {
        _chars.Dispose();
        if (_adapter is { IsDisposed: false })
        {
            _adapter.Flush();
        }

        _adapter?.Dispose();
        _stream?.Dispose();
        Return(ref _symbolFlags);
        Return(ref _tags);
        Return(ref _markup);
        _markupLength = 0;
    }

    private void Flush() => _adapter?.Flush();

    private static bool HasBothQuotes(ReadOnlySpan<char> text) => text.IndexOf('"') >= 0 && text.IndexOf('\'') >= 0;

    private void WriteDoctype(in XmlDoctypeInfo doctype)
    {
        Put("<!DOCTYPE ");
        Put(doctype.Name);
        if (!doctype.PublicId.IsEmpty)
        {
            Put(" PUBLIC ");
            PutQuoted(doctype.PublicId);
            Put(' ');
            PutQuoted(doctype.SystemId);
        }
        else if (!doctype.SystemId.IsEmpty)
        {
            Put(" SYSTEM ");
            PutQuoted(doctype.SystemId);
        }

        if (!doctype.InternalSubset.IsEmpty)
        {
            Put(" [");
            Put(doctype.InternalSubset);
            Put(']');
        }

        Put('>');
    }

    private void WriteStartTag()
    {
        PutOpenTag(_pending);
        var span = _chars.WrittenSpan;
        for (var pass = 0; pass < (_canonical ? 1 : 2); pass++)
        {
            for (var i = 0; i < _entryCount; i++)
            {
                var e = _entries[i];
                if (e.Drop || (!_canonical && e.IsDecl != (pass == 0)))
                {
                    continue;
                }

                var prefix = Str(e.Name.Prefix);
                if (!e.IsDecl)
                {
                    PutMarkup(" ", prefix, Str(e.Name.Local), "=\"");
                    PutEscaped(span.Slice(e.ValStart, e.ValLen), attribute: true);
                }
                else
                {
                    // A declaration is the attribute xmlns or xmlns:prefix.
                    var isDefault = prefix.Length == 0;
                    PutMarkup(" ", isDefault ? "" : "xmlns", isDefault ? "xmlns" : prefix, "=\"");
                    PutEscaped(Str(e.Name.NamespaceUri).AsSpan(), attribute: true);
                }

                Put('"');
            }
        }
    }

    // Canonical XML separates the nodes outside the document element by line feeds: after each in the prolog, before each in the epilog.
    private void PutLineFeedBefore()
    {
        if (_c14n && _depth == 0 && _rootSeen)
        {
            Put('\n');
        }
    }

    private void PutLineFeedAfter()
    {
        if (_c14n && _depth == 0 && !_rootSeen)
        {
            Put('\n');
        }
    }

    private void Push(XmlName name, int mark, int renderMark)
    {
        if (_depth == _open.Length)
        {
            Array.Resize(ref _open, _depth * 2);
        }

        _open[_depth] = new Frame(name, mark, renderMark);
        _depth++;
    }

    private void AddEntry(Entry entry)
    {
        if (_entryCount == _entries.Length)
        {
            Array.Resize(ref _entries, _entryCount * 2);
        }

        _entries[_entryCount++] = entry;
    }

    private void CloseTag()
    {
        _started = true;
        if (_tagOpen)
        {
            _tagOpen = false;
            Put('>');
        }
    }

    private void InTag()
    {
        if (!_inTag)
        {
            throw new InvalidOperationException("The event is only valid between StartElement and EndAttributes.");
        }
    }

    private void NotInTag()
    {
        if (_inTag)
        {
            throw new InvalidOperationException("EndAttributes must end the start tag before this event.");
        }
    }

    private static XmlWriteException Error(XmlErrorCode code) => new(code);

    private static bool IsUtf16(XmlWriterOptions? options) =>
        options
            is {
                Canonical: false,
                Canonicalization: XmlCanonicalizationMethod.None,
                Encoding: XmlWriterEncoding.Utf16
            };
}
