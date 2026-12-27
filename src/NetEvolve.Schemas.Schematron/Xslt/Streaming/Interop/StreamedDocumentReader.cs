namespace NetEvolve.Schemas.Schematron.Xslt.Streaming.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The streamed source of <c>xsl:source-document</c> (#2509): it reads the resource once with <see cref="XmlReader"/>, keeps the open
/// ancestors (the spine), and materializes every element at the depth of the selection as a burst: a document of its own that holds
/// the ancestors with their attributes and namespaces and the whole element. The burst is released when the next one is read.
/// </summary>
/// <remarks>
/// Limitations: the reader is <see cref="XmlReader"/>, so an XML 1.1 document is not well-formed here. Every element at the depth is
/// materialized, also one that the selection does not name, so memory follows the largest of them.
/// </remarks>
internal sealed class StreamedDocumentReader : IDisposable
{
    private readonly XsltFrame _frame;
    private readonly IXsltStreamingRun _run;
    private readonly DocumentLocation _location;
    private readonly string _uri;
    private readonly int _depth;
    private readonly List<Tag> _spine = [];
    private readonly XmlTreeBuilder _builder;
    private ResourceResult _resource;
    private LimitedReadStream? _limited;
    private XmlReader? _reader;

    /// <summary>Initializes a new instance of the <see cref="StreamedDocumentReader"/> class; nothing is read yet.</summary>
    /// <param name="frame">The frame, which receives the problem of a failure.</param>
    /// <param name="run">The run that opens the resource.</param>
    /// <param name="uri">The absolute URI of the document.</param>
    /// <param name="depth">The depth of the elements of a burst, one for the document element.</param>
    /// <param name="location">The location of the instruction.</param>
    internal StreamedDocumentReader(
        XsltFrame frame,
        IXsltStreamingRun run,
        string uri,
        int depth,
        DocumentLocation location
    )
    {
        _frame = frame;
        _run = run;
        _uri = uri;
        _depth = depth;
        _location = location;
        _builder = new XmlTreeBuilder(null, uri) { BaseUriString = uri };
    }

    /// <summary>Gets a value indicating whether the document failed; the frame holds the problem.</summary>
    internal bool Failed { get; private set; }

    /// <summary>Reads up to the next burst.</summary>
    /// <param name="burst">The focus on the document node of the burst.</param>
    /// <returns><see langword="false"/> at the end of the document and after a failure.</returns>
    internal bool MoveNext(out QueryFocus burst)
    {
        burst = default;
        if (Failed || (_reader is null && !Open()))
        {
            return false;
        }

        try
        {
            while (Read())
            {
                if (_reader!.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                var level = _reader.Depth;
                if (level < _depth - 1)
                {
                    _spine.RemoveRange(level, _spine.Count - level);
                    _spine.Add(Tag.Read(_reader));
                    continue;
                }

                var tree = Materialize();
                if (tree is null)
                {
                    return false;
                }

                if (_run.DocumentFilter is { } filter)
                {
                    tree = filter(tree);
                }

                burst = new QueryFocus(new XPathNode(new Xml.Contracts.XmlNode(tree, 0)), 1, 1);
                return true;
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
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        _reader = XmlReader.Create(_limited, settings);
        return true;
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

    // The same XPath error code as document() raises for a document that it cannot load.
    private bool NotAvailable(string reason) =>
        Fail(
            new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                $"The document '{_uri}' is not available: {reason}",
                _location,
                "FODC0002",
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

    // The reader is on the start tag of the element of the burst; the builder receives the spine, the element, and its content.
    private XmlDocumentTree? Materialize()
    {
        var level = _reader!.Depth;
        _builder.StartDocument(default);
        for (var i = 0; i < level; i++)
        {
            Start(_spine[i]);
        }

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
        for (var i = 0; i < level; i++)
        {
            _builder.EndElement(default);
        }

        _builder.EndDocument();
        return _builder.Complete();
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
