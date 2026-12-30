namespace NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The streamed source of <c>xsl:source-document</c> (#2509): it reads the resource once with <see cref="XmlReader"/>, keeps the open
/// ancestors (the spine), and materializes every element at the depth of the selection as a burst: a document of its own that holds
/// the ancestors with their attributes and namespaces and the whole element. The burst is released when the next one is read.
/// </summary>
/// <remarks>
/// <see cref="XmlReader"/> reads XML 1.0 only, so a resource that declares version 1.1 is loaded from the same stream as a whole tree,
/// which is then the only burst. Limitations: such a document is held in memory as a whole. Every element at the depth is
/// materialized, also one that the selection does not name, so memory follows the largest of them.
/// </remarks>
internal sealed class StreamedDocumentReader : IDisposable
{
    private readonly XsltFrame _frame;
    private readonly IXsltStreamingRun _run;
    private readonly DocumentLocation _location;
    private readonly string _uri;
    private readonly int _depth;
    private readonly XsltAccumulatorProvider.Pass? _accumulators;
    private readonly List<Tag> _spine = [];
    private readonly List<(string Text, XmlTextKind Kind)> _text = [];
    private readonly XmlTreeBuilder _builder;
    private ResourceResult _resource;
    private LimitedReadStream? _limited;
    private XmlReader? _reader;
    private XmlDocumentTree? _whole;
    private bool _opened;

    /// <summary>Initializes a new instance of the <see cref="StreamedDocumentReader"/> class; nothing is read yet.</summary>
    /// <param name="frame">The frame, which receives the problem of a failure.</param>
    /// <param name="run">The run that opens the resource.</param>
    /// <param name="uri">The absolute URI of the document.</param>
    /// <param name="depth">The depth of the elements of a burst, one for the document element.</param>
    /// <param name="accumulators">The accumulators that are updated while the document is read, when the schema declares any.</param>
    /// <param name="location">The location of the instruction.</param>
    internal StreamedDocumentReader(
        XsltFrame frame,
        IXsltStreamingRun run,
        string uri,
        int depth,
        XsltAccumulatorProvider.Pass? accumulators,
        DocumentLocation location
    )
    {
        _frame = frame;
        _run = run;
        _uri = uri;
        _depth = depth;
        _accumulators = accumulators;
        _location = location;
        _builder = new XmlTreeBuilder(null, uri) { BaseUriString = uri };
    }

    /// <summary>Gets a value indicating whether the document failed; the frame holds the problem.</summary>
    internal bool Failed { get; private set; }

    /// <summary>
    /// Reads the whole document and applies the rules to the children of the document node, and through the built-in rules to their
    /// descendants. A node that needs its subtree is materialized; the others are seen with their ancestors and start tag only.
    /// </summary>
    /// <param name="rules">The template rules.</param>
    /// <param name="sink">The sink that receives the result.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the document or a rule failed.</returns>
    internal QueryStatus TryDispatch(IXsltStreamedRules rules, ISequenceSink sink)
    {
        EnsureOpen();
        if (Failed)
        {
            return QueryStatus.Problem;
        }

        try
        {
            var status = TryReadChildren(rules, sink, 0, 0);
            return status == QueryStatus.Ok && _limited!.IsExceeded && !TooLarge() ? QueryStatus.Problem : status;
        }
        catch (XmlException error)
        {
            _ = _limited!.IsExceeded ? TooLarge() : NotAvailable(error.Message);
            return QueryStatus.Problem;
        }
    }

    /// <summary>Gets the document node of an XML 1.1 document, which is loaded as a whole tree instead of being streamed.</summary>
    /// <param name="focus">The focus on the document node.</param>
    internal bool TryTakeWhole(out QueryFocus focus)
    {
        EnsureOpen();
        focus = default;
        if (_whole is not { } whole)
        {
            return false;
        }

        _whole = null;
        focus = new QueryFocus(Root(whole), 1, 1);
        return true;
    }

    /// <summary>Reads up to the next burst.</summary>
    /// <param name="burst">The focus on the document node of the burst.</param>
    /// <returns><see langword="false"/> at the end of the document and after a failure.</returns>
    internal bool MoveNext(out QueryFocus burst)
    {
        if (TryTakeWhole(out burst))
        {
            return true;
        }

        if (Failed || _reader is null)
        {
            return false;
        }

        try
        {
            while (Read())
            {
                var type = _reader!.NodeType;
                var level = _reader.Depth;
                if (IsText(type))
                {
                    // Adjacent text is one node. Outside the document element there is only white space, which is no node.
                    if (level > 0 && _accumulators is { Tracks: true })
                    {
                        AddText(type);
                    }

                    continue;
                }

                // The pending text is inside the element that ends here.
                var parents = type == XmlNodeType.EndElement ? level + 1 : level;
                if (_text.Count > 0 && !Update(_accumulators!.Leaf(Spine(parents, XmlNodeType.Text), parents)))
                {
                    return false;
                }

                if (type == XmlNodeType.Element && level >= _depth - 1)
                {
                    var tree = Materialize();
                    if (tree is null)
                    {
                        return false;
                    }

                    var root = Root(tree);
                    burst = new QueryFocus(root, 1, 1);
                    return _accumulators is null || Update(_accumulators.Burst(root, level));
                }

                if (!Pass(type, level))
                {
                    return false;
                }
            }
        }
        catch (XmlException error)
        {
            return _limited!.IsExceeded ? TooLarge() : NotAvailable(error.Message);
        }

        // A breached limit of Read has failed already.
        return !Failed && _limited!.IsExceeded && TooLarge();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _reader?.Dispose();
        _limited?.Dispose();
        _resource.Dispose();
        _builder.Dispose();
    }

    private void EnsureOpen()
    {
        if (!_opened)
        {
            _opened = true;
            _ = Open();
        }
    }

    private static bool IsText(XmlNodeType type) =>
        type is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace;

    private void AddText(XmlNodeType type) =>
        _text.Add((_reader!.Value, type == XmlNodeType.CDATA ? XmlTextKind.CData : XmlTextKind.Text));

    // The nodes at one level up to the end of their parent. Without rules they are only given to the accumulators.
    private QueryStatus TryReadChildren(IXsltStreamedRules? rules, ISequenceSink sink, int level, int position)
    {
        var tracks = _accumulators is { Tracks: true };
        while (Read())
        {
            var type = _reader!.NodeType;
            if (IsText(type))
            {
                // Adjacent text is one node. Outside the document element there is only white space, which is no node.
                if (level > 0 && (rules is not null || tracks))
                {
                    AddText(type);
                }

                continue;
            }

            if (_text.Count > 0 && TryLeaf(rules, sink, level, XmlNodeType.Text, ref position) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            var status = type switch
            {
                XmlNodeType.Element => TryElement(rules, sink, level, ref position),
                XmlNodeType.Comment or XmlNodeType.ProcessingInstruction => TryLeaf(
                    rules,
                    sink,
                    level,
                    type,
                    ref position
                ),
                _ => QueryStatus.Ok,
            };
            if (status == QueryStatus.Problem || type == XmlNodeType.EndElement)
            {
                return status;
            }
        }

        return Failed ? QueryStatus.Problem : QueryStatus.Ok;
    }

    private QueryStatus TryElement(IXsltStreamedRules? rules, ISequenceSink sink, int level, ref int position)
    {
        var empty = _reader!.IsEmptyElement;
        _spine.RemoveRange(level, _spine.Count - level);
        _spine.Add(Tag.Read(_reader));
        var tracks = _accumulators is { Tracks: true };
        var node = default(XPathNode);
        var rule = default(XsltMatchRule?);
        if (rules is not null)
        {
            node = Descend(Spine(level + 1), level + 1);
            if (rules.TryChoose(in node, out rule, out var subtree) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            if (subtree)
            {
                var tree = Materialize();
                if (tree is null)
                {
                    return QueryStatus.Problem;
                }

                var root = Root(tree);
                if (_accumulators is not null && !Update(_accumulators.Burst(root, level)))
                {
                    return QueryStatus.Problem;
                }

                return rules.TryRun(Descend(root, level + 1), ++position, rule, sink, null);
            }
        }

        if (tracks && !Update(_accumulators!.Enter(Spine(level + 1), level)))
        {
            return QueryStatus.Problem;
        }

        var read = empty;
        if (rules is not null)
        {
            QueryStatus Children(int preceding, ISequenceSink output)
            {
                if (read)
                {
                    return QueryStatus.Ok;
                }

                read = true;
                return TryReadChildren(rules, output, level + 1, preceding);
            }

            if (rules.TryRun(in node, ++position, rule, sink, Children) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }
        }

        // A rule that does not go into the element (on-no-match="deep-skip") leaves its content to be read.
        if (!read && TryReadChildren(null, sink, level + 1, 0) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        return !tracks || Update(_accumulators!.Leave(Spine(level + 1), level)) ? QueryStatus.Ok : QueryStatus.Problem;
    }

    // A text, comment, or processing instruction inside the open elements.
    private QueryStatus TryLeaf(
        IXsltStreamedRules? rules,
        ISequenceSink sink,
        int level,
        XmlNodeType type,
        ref int position
    )
    {
        var root = Spine(level, type);
        // xsl:strip-space may have removed the node.
        var node = Descend(root, level).FirstChild();
        var rule = default(XsltMatchRule?);
        var matches = rules is not null && !node.IsEmpty();
        if (matches && rules!.TryChoose(in node, out rule, out _) == QueryStatus.Problem)
        {
            return QueryStatus.Problem;
        }

        if (_accumulators is not null)
        {
            // A matched node gets the values that the accumulator functions read in its template.
            var status =
                rule is not null ? _accumulators.Burst(root, level)
                : _accumulators.Tracks ? _accumulators.Leaf(root, level)
                : QueryStatus.Ok;
            if (!Update(status))
            {
                return QueryStatus.Problem;
            }
        }

        return matches ? rules!.TryRun(in node, ++position, rule, sink, null) : QueryStatus.Ok;
    }

    private static XPathNode Descend(XPathNode node, int levels)
    {
        for (var i = 0; i < levels; i++)
        {
            node = node.FirstChild();
        }

        return node;
    }

    private XPathNode Root(XmlDocumentTree tree)
    {
        if (_run.DocumentFilter is { } filter)
        {
            tree = filter(tree);
        }

        return new XPathNode(new Xml.Contracts.XmlNode(tree, 0));
    }

    private bool Open()
    {
        if (!_run.TryOpenDocument(_uri, _location, out _resource, out var problem))
        {
            return Fail(in problem);
        }

        var limit = _run.Limits.MaxResourceSize;
        var stream = _resource.Stream;
        if (stream is null ? _resource.Content.Length > limit : stream.CanSeek && stream.Length > limit)
        {
            return TooLarge();
        }

        _limited = new LimitedReadStream(stream ?? new MemoryStream(_resource.Content.ToArray(), false), limit);
        // ponytail: the declaration is looked for in the first 1024 bytes; one padded beyond that is not available.
        var head = new byte[1024];
        var length = 0;
        int read;
        while (
            length < head.Length
            && Array.IndexOf(head, (byte)'>', 0, length) < 0
            && (read = _limited.Read(head, length, head.Length - length)) > 0
        )
        {
            length += read;
        }

        if (DeclaresXml11(head.AsSpan(0, length)))
        {
            return LoadWhole(head, length);
        }

        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        _reader = XmlReader.Create(new ReplayStream(head, length, _limited), settings);
        return true;
    }

    // Zero bytes and byte order marks are skipped, which reads the declaration of UTF-8, UTF-16, and UTF-32 alike.
    private static bool DeclaresXml11(ReadOnlySpan<byte> head)
    {
        var text = new StringBuilder(head.Length);
        foreach (var value in head)
        {
            if (value is not (0 or 0xEF or 0xBB or 0xBF or 0xFE or 0xFF))
            {
                _ = text.Append((char)value);
            }
        }

        var rest = text.ToString();
        return Skip(ref rest, "<?xml")
            && Skip(ref rest, "version")
            && Skip(ref rest, "=")
            && (Skip(ref rest, "\"1.1\"") || Skip(ref rest, "'1.1'"));

        static bool Skip(ref string rest, string token)
        {
            if (!rest.StartsWith(token, StringComparison.Ordinal))
            {
                return false;
            }

            rest = rest.Substring(token.Length).TrimStart();
            return true;
        }
    }

    // The tree evaluation of an XML 1.1 document, on the resource that is open already: no second request.
    private bool LoadWhole(byte[] head, int length)
    {
        _frame.CancellationToken.ThrowIfCancellationRequested();
        using var content = new MemoryStream();
        content.Write(head, 0, length);
        _limited!.CopyTo(content);
        if (_limited.IsExceeded)
        {
            return TooLarge();
        }

        var limits = _run.Limits;
        var documentUri = UriReference.AbsoluteOrNull(_resource.SystemId ?? _uri);
        var options = XmlReaderOptions
            .Default.WithXml11Processing(true)
            .WithLimits(
                XmlReaderLimits
                    .Default.WithMaxElementDepth(limits.MaxDepth)
                    .WithMaxAttributesPerElement(limits.MaxAttributesPerElement)
            );
        try
        {
            _whole = XmlDocumentLoader.LoadFromMemoryWithSystemId(content.ToArray().AsMemory(), options, documentUri);
            return true;
        }
        catch (XmlParseException error)
        {
            return error.Diagnostic is { } diagnostic && diagnostic.Code.CoreCode != default
                ? Breach(diagnostic.Code.CoreCode, diagnostic.Message)
                : NotAvailable(error.Message);
        }
    }

    private bool TooLarge() =>
        Fail(
            new SchematronProblem(
                CoreDiagnosticCodes.ResourceSizeLimitExceeded,
                $"The resource '{_uri}' is larger than {_run.Limits.MaxResourceSize} bytes.",
                _location,
                uncatchable: true
            )
        );

    // The code of document(), which the tree evaluation of xsl:source-document calls, for a document that it cannot load.
    private bool NotAvailable(string reason) =>
        Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                $"The document '{_uri}' is not available: {reason}",
                _location,
                "XTRE1160",
                "http://www.w3.org/2005/xqt-errors"
            )
        );

    private bool Fail(in SchematronProblem problem)
    {
        _ = _frame.Fail(in problem);
        Failed = true;
        return false;
    }

    private bool Breach(DiagnosticCode code, string message) =>
        Fail(new SchematronProblem(code, message, _location, uncatchable: true));

    // Every node read is a cancellation point and is checked against the limits of the tree loader.
    private bool Read()
    {
        _frame.CancellationToken.ThrowIfCancellationRequested();
        if (!_reader!.Read())
        {
            return false;
        }

        if (_reader.NodeType == XmlNodeType.Element)
        {
            var limits = _run.Limits;
            if (_reader.Depth >= limits.MaxDepth)
            {
                return Breach(
                    CoreDiagnosticCodes.DepthLimitExceeded,
                    $"The document '{_uri}' is nested deeper than {limits.MaxDepth} elements."
                );
            }

            if (_reader.AttributeCount > limits.MaxAttributesPerElement)
            {
                return Breach(
                    CoreDiagnosticCodes.AttributeLimitExceeded,
                    $"An element of '{_uri}' has more than {limits.MaxAttributesPerElement} attributes."
                );
            }
        }

        return true;
    }

    // A node outside the bursts: it extends or shortens the spine, and the accumulators see it.
    private bool Pass(XmlNodeType type, int level)
    {
        var tracks = _accumulators is { Tracks: true };
        switch (type)
        {
            case XmlNodeType.Element:
                _spine.RemoveRange(level, _spine.Count - level);
                var empty = _reader!.IsEmptyElement;
                _spine.Add(Tag.Read(_reader));
                return !tracks
                    || (
                        Update(_accumulators!.Enter(Spine(level + 1), level))
                        && (!empty || Update(_accumulators.Leave(Spine(level + 1), level)))
                    );
            case XmlNodeType.EndElement:
                return !tracks || Update(_accumulators!.Leave(Spine(level + 1), level));
            case XmlNodeType.Comment:
            case XmlNodeType.ProcessingInstruction:
                return !tracks || Update(_accumulators!.Leaf(Spine(level, type), level));
            default:
                return true;
        }
    }

    // The open elements down to the given count, and the pending text or the current comment or processing instruction inside.
    private XPathNode Spine(int count, XmlNodeType leaf = XmlNodeType.None)
    {
        Open(count);
        switch (leaf)
        {
            case XmlNodeType.Text:
                foreach (var (text, kind) in _text)
                {
                    _builder.Text(text.AsSpan(), kind);
                }

                _text.Clear();
                break;
            case XmlNodeType.Comment:
                _builder.Comment(_reader!.Value.AsSpan());
                break;
            case XmlNodeType.ProcessingInstruction:
                _builder.ProcessingInstruction(Intern(_reader!.Name), _reader.Value.AsSpan());
                break;
        }

        return Root(Close(count));
    }

    private void Open(int count)
    {
        _builder.StartDocument(default);
        for (var i = 0; i < count; i++)
        {
            _ = Start(_spine[i]);
        }
    }

    private XmlDocumentTree Close(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _builder.EndElement(default);
        }

        _builder.EndDocument();
        return _builder.Complete();
    }

    private bool Update(QueryStatus status)
    {
        if (status != QueryStatus.Problem)
        {
            return true;
        }

        var problem = _accumulators!.Problem;
        return Fail(in problem);
    }

    // The reader is on the start tag of the element of the burst; the builder receives the spine, the element, and its content.
    private XmlDocumentTree? Materialize()
    {
        var level = _reader!.Depth;
        Open(level);

        var open = level;
        while (true)
        {
            switch (_reader.NodeType)
            {
                case XmlNodeType.Element:
                    var empty = _reader.IsEmptyElement;
                    var tag = Tag.Read(_reader);
                    var name = Start(tag);
                    if (empty)
                    {
                        _builder.EndElement(name);
                    }
                    else
                    {
                        open++;
                    }

                    break;
                case XmlNodeType.EndElement:
                    _builder.EndElement(default);
                    open--;
                    break;
                case XmlNodeType.Text:
                case XmlNodeType.Whitespace:
                case XmlNodeType.SignificantWhitespace:
                    _builder.Text(_reader.Value.AsSpan(), XmlTextKind.Text);
                    break;
                case XmlNodeType.CDATA:
                    _builder.Text(_reader.Value.AsSpan(), XmlTextKind.CData);
                    break;
                case XmlNodeType.Comment:
                    _builder.Comment(_reader.Value.AsSpan());
                    break;
                case XmlNodeType.ProcessingInstruction:
                    _builder.ProcessingInstruction(Intern(_reader.Name), _reader.Value.AsSpan());
                    break;
            }

            if (open == level || !Read())
            {
                break;
            }
        }

        if (Failed)
        {
            return null;
        }

        // An unfinished element ends in an XmlException of Read, so only the spine is open here.
        return Close(level);
    }

    private XmlName Start(Tag tag)
    {
        var name = new XmlName(Intern(tag.Prefix), Intern(tag.Local), Intern(tag.Uri));
        _builder.StartElement(name, default);
        foreach (var (prefix, uri) in tag.Namespaces)
        {
            _builder.NamespaceDeclaration(Intern(prefix), Intern(uri));
        }

        foreach (var (prefix, local, uri, value) in tag.Attributes)
        {
            _builder.Attribute(new XmlName(Intern(prefix), Intern(local), Intern(uri)), value.AsSpan());
        }

        _builder.EndAttributes();
        return name;
    }

    private XmlSymbol Intern(string text) => _builder.Names.Intern(text.AsSpan());

    // XmlReader reads the bytes that the declaration check has taken, then the rest of the resource.
    private sealed class ReplayStream(byte[] head, int length, Stream rest) : Stream
    {
        private int _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= length)
            {
                return rest.Read(buffer, offset, count);
            }

            var copied = Math.Min(count, length - _position);
            Array.Copy(head, _position, buffer, offset, copied);
            _position += copied;
            return copied;
        }

        public override void Flush() { }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed record Tag(
        string Prefix,
        string Local,
        string Uri,
        List<(string Prefix, string Uri)> Namespaces,
        List<(string Prefix, string Local, string Uri, string Value)> Attributes
    )
    {
        private const string XmlnsNamespace = "http://www.w3.org/2000/xmlns/";

        // Leaves the reader on the element.
        internal static Tag Read(XmlReader reader)
        {
            var tag = new Tag(reader.Prefix, reader.LocalName, reader.NamespaceURI, [], []);
            while (reader.MoveToNextAttribute())
            {
                if (string.Equals(reader.NamespaceURI, XmlnsNamespace, StringComparison.Ordinal))
                {
                    tag.Namespaces.Add((reader.Prefix.Length == 0 ? string.Empty : reader.LocalName, reader.Value));
                }
                else
                {
                    tag.Attributes.Add((reader.Prefix, reader.LocalName, reader.NamespaceURI, reader.Value));
                }
            }

            _ = reader.MoveToElement();
            return tag;
        }
    }
}
