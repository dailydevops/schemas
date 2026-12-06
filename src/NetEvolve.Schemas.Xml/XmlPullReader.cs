namespace NetEvolve.Schemas.Xml;

using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// A pull-style facade over the push core: <see cref="Read"/> or <see cref="ReadAsync"/> moves to the next event and the
/// properties describe it, so no sink has to be written.
/// </summary>
/// <remarks>
/// <para>
/// The facade is a sink of its own. Each pump of the wrapped <see cref="IXmlReader"/> fills an internal event queue, which
/// <see cref="Read"/> then walks one event at a time; the core and <see cref="IXmlSink"/> are unchanged and no second parser exists.
/// The core pumps a whole span or sequence document in one call, so the queue holds every event of such a document, and a stream is
/// read to its end before the first event is returned. The events are those of the push core, one per sink member, except that
/// consecutive text events are merged into one <see cref="XmlEventKind.Text"/> event; <see cref="TextKind"/> is the kind of the first
/// segment. Attributes and namespace declarations are events of their own, between the start of an element and
/// <see cref="XmlEventKind.EndAttributes"/>.
/// </para>
/// <para>
/// The span accessors stay valid until the next <see cref="Read"/>. After the last event <see cref="Read"/> returns
/// <see langword="false"/>; <see cref="Status"/> then tells whether the document <see cref="XmlReadStatus.Completed"/> or the
/// input is not well formed (<see cref="XmlReadStatus.Error"/> and <see cref="Diagnostic"/>); the events before an error are
/// still returned. Not thread-safe. Dispose the reader to release the wrapped reader.
/// </para>
/// </remarks>
public sealed class XmlPullReader : IDisposable
{
    private readonly XmlPullEventQueue _queue;
    private readonly XmlReaderOptions? _options;
    private readonly Stream? _stream;
    private readonly bool _leaveOpen;
    private IXmlReader? _reader;
    private XmlStreamReader<XmlPullEventQueue>? _streamReader;
    private XmlReadStatus _status = XmlReadStatus.NeedMoreData;
    private int _index = -1;
    private bool _finished;
    private bool _disposed;

    private XmlPullReader(
        XmlPullEventQueue queue,
        IXmlReader? reader,
        Stream? stream,
        XmlReaderOptions? options,
        bool leaveOpen
    )
    {
        _queue = queue;
        _reader = reader;
        _stream = stream;
        _options = options;
        _leaveOpen = leaveOpen;
    }

    /// <summary>Gets the kind of the current event, <see langword="null"/> before the first and after the last <see cref="Read"/>.</summary>
    public XmlEventKind? EventKind => Current is { } entry ? entry.Kind : null;

    /// <summary>Gets the table that resolves the symbols of <see cref="Name"/>.</summary>
    public XmlNameTable Names => _queue.Names;

    /// <summary>Gets the resolved name of an element or attribute event; the target of a processing instruction is its local part, and a namespace declaration holds the prefix and the URI.</summary>
    public XmlName Name => Current is { } entry ? entry.Name : default;

    /// <summary>Gets the local name, the target of a processing instruction, or an empty string.</summary>
    public string LocalName => Names.GetString(Name.Local);

    /// <summary>Gets the local name as characters; valid until the next <see cref="Read"/>.</summary>
    public ReadOnlySpan<char> LocalNameSpan => LocalName.AsSpan();

    /// <summary>Gets the prefix of the name or of a namespace declaration, an empty string for none.</summary>
    public string Prefix => Names.GetString(Name.Prefix);

    /// <summary>Gets the namespace URI of the name or of a namespace declaration, an empty string for none.</summary>
#pragma warning disable CA1056 // URIs are strings, like XmlReaderOptions.BaseUri (#103).
    public string NamespaceUri => Names.GetString(Name.NamespaceUri);
#pragma warning restore CA1056

    /// <summary>
    /// Gets the value: the attribute value, the text, the comment, the data of a processing instruction, the version of the XML
    /// declaration, or the root name of the document type; an empty string for any other event.
    /// </summary>
    public string Value => ValueSpan.ToString();

    /// <summary>Gets <see cref="Value"/> as characters; valid until the next <see cref="Read"/>.</summary>
    public ReadOnlySpan<char> ValueSpan => Current is { } entry ? _queue.Slice(entry.Start, entry.Length) : default;

    /// <summary>Gets the XML version of the <see cref="XmlEventKind.StartDocument"/> event: the declared version, <c>1.0</c> without a declaration; an empty string at any other event.</summary>
    public string Version =>
        Current is { Kind: XmlEventKind.StartDocument } entry
            ? entry.Length == 0
                ? "1.0"
                : _queue.Slice(entry.Start, entry.Length).ToString()
            : string.Empty;

    /// <summary>Gets the declared encoding of the <see cref="XmlEventKind.StartDocument"/> event, an empty string when none.</summary>
    public string Encoding =>
        Current is { Kind: XmlEventKind.StartDocument } entry
            ? _queue.Slice(entry.AuxStart, entry.AuxLength).ToString()
            : string.Empty;

    /// <summary>Gets the declared standalone value of the <see cref="XmlEventKind.StartDocument"/> event, <see langword="null"/> when absent.</summary>
    public bool? Standalone => Current is { Kind: XmlEventKind.StartDocument } entry ? entry.Standalone : null;

    /// <summary>Gets the origin of the characters of a <see cref="XmlEventKind.Text"/> event, the kind of its first segment.</summary>
    public XmlTextKind TextKind => Current is { Kind: XmlEventKind.Text } entry ? entry.TextKind : XmlTextKind.Text;

    /// <summary>Gets the position of the start tag of a <see cref="XmlEventKind.StartElement"/> event, the default position otherwise.</summary>
    public XmlPosition ElementPosition =>
        Current is { Kind: XmlEventKind.StartElement } entry ? entry.Position : default;

    /// <summary>Gets the position the core reached after its last pump; this is the end of the input once the pump completed.</summary>
    public XmlPosition Position => _streamReader?.Position ?? _reader?.Position ?? default;

    /// <summary>Gets the position of the first character of the last token the core pumped, the default position for a stream.</summary>
    public XmlPosition TokenStart => _streamReader is null ? _reader?.TokenStart ?? default : default;

    /// <summary>Gets the error, <see langword="null"/> unless <see cref="Status"/> is <see cref="XmlReadStatus.Error"/>.</summary>
    public XmlDiagnostic? Diagnostic => _streamReader is not null ? _streamReader.Diagnostic : _reader?.Diagnostic;

    /// <summary>
    /// Gets the status of the last pump: <see cref="XmlReadStatus.NeedMoreData"/> before the first <see cref="Read"/>, then
    /// <see cref="XmlReadStatus.Completed"/> or <see cref="XmlReadStatus.Error"/> once the core reached the end.
    /// </summary>
    public XmlReadStatus Status => _status;

    private XmlPullEventQueue.Entry? Current => _index >= 0 && _index < _queue.Count ? _queue[_index] : null;

    /// <summary>Creates a reader over a string.</summary>
    /// <param name="xml">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="xml"/> is <see langword="null"/>.</exception>
    public static XmlPullReader Create(string xml, XmlReaderOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(xml);

        return Create(xml.AsSpan(), options);
    }

    /// <summary>Creates a reader over a copy of the characters.</summary>
    /// <param name="xml">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPullReader Create(ReadOnlySpan<char> xml, XmlReaderOptions? options = null) =>
        new(new XmlPullEventQueue(NamesOf(options)), XmlPipelineReader.Create(xml, options), null, options, false);

    /// <summary>Creates a reader over a copy of the bytes; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="xml">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPullReader Create(ReadOnlySpan<byte> xml, XmlReaderOptions? options = null) =>
        new(new XmlPullEventQueue(NamesOf(options)), XmlPipelineReader.Create(xml, options), null, options, false);

    /// <summary>Creates a reader over a push reader, for example an <c>XmlSequenceReader</c> over a segmented sequence.</summary>
    /// <param name="reader">The push reader; the facade pumps it and disposes it when it is <see cref="IDisposable"/>.</param>
    /// <param name="names">The name table of the events, <see langword="null"/> for a new table.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> is <see langword="null"/>.</exception>
    public static XmlPullReader Create(IXmlReader reader, XmlNameTable? names = null)
    {
        ArgumentNullException.ThrowIfNull(reader);

        return new XmlPullReader(new XmlPullEventQueue(names ?? NamesOf(null)), reader, null, null, false);
    }

    /// <summary>Creates a reader over a stream, read from its current position when the first event is requested.</summary>
    /// <param name="stream">The stream; <see cref="ReadAsync"/> reads it asynchronously, <see cref="Read"/> reads it synchronously.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the stream open on <see cref="Dispose"/>.</param>
    /// <returns>The reader.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    public static XmlPullReader Create(Stream stream, XmlReaderOptions? options = null, bool leaveOpen = true)
    {
        ArgumentNullException.ThrowIfNull(stream);

        return new XmlPullReader(new XmlPullEventQueue(NamesOf(options)), null, stream, options, leaveOpen);
    }

    /// <summary>Moves to the next event.</summary>
    /// <returns><see langword="true"/> when there is an event; <see langword="false"/> at the end or after an error, see <see cref="Status"/>.</returns>
    /// <exception cref="ObjectDisposedException">The reader is disposed.</exception>
    public bool Read()
    {
        ThrowIfDisposed();

        if (MoveNext())
        {
            return true;
        }

        if (_finished)
        {
            return false;
        }

        if (_reader is null)
        {
            // A stream read synchronously: the whole input is read first, like the asynchronous path.
            using var copy = new MemoryStream();
            _stream!.CopyTo(copy);
            _reader = XmlPipelineReader.Create(copy.ToArray(), _options);
        }

        Fill();
        return MoveNext();
    }

    /// <summary>Moves to the next event; a stream is read asynchronously.</summary>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns><see langword="true"/> when there is an event; <see langword="false"/> at the end or after an error, see <see cref="Status"/>.</returns>
    /// <exception cref="ObjectDisposedException">The reader is disposed.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public async ValueTask<bool> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ThrowIfDisposed();

        if (MoveNext())
        {
            return true;
        }

        if (_finished)
        {
            return false;
        }

        if (_reader is null)
        {
            _streamReader ??= new XmlStreamReader<XmlPullEventQueue>(_stream!, _queue, _options, leaveOpen: _leaveOpen);
            _queue.Reset();
            _index = -1;
            _status = await _streamReader.ReadAsync(cancellationToken).ConfigureAwait(false);
            _finished = true;
        }
        else
        {
            Fill();
        }

        return MoveNext();
    }

    /// <summary>Releases the wrapped reader and, unless it was left open, the stream.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        (_reader as IDisposable)?.Dispose();
        _streamReader?.Dispose();
        if (_streamReader is null && !_leaveOpen)
        {
            _stream?.Dispose();
        }
    }

    private static XmlNameTable NamesOf(XmlReaderOptions? options) =>
        options?.NameTable ?? new SpanInterningNameTable((options ?? XmlReaderOptions.Default).Limits.MaxDistinctNames);

    private bool MoveNext()
    {
        if (_index + 1 < _queue.Count)
        {
            _index++;
            return true;
        }

        _index = _queue.Count;
        return false;
    }

    // Pumps the core once; a pump that brings no event ends the reading, so a core that keeps asking for data cannot loop.
    private void Fill()
    {
        _queue.Reset();
        _index = -1;
        var sink = _queue;
        _status = _reader!.Pump(ref sink);
        _finished = _status != XmlReadStatus.NeedMoreData || _queue.Count == 0;
    }

    // The explicit throw is the repo convention: ObjectDisposedException.ThrowIf does not exist on netstandard2.0 (decision #449).
#pragma warning disable CA1513
    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(XmlPullReader));
        }
    }
#pragma warning restore CA1513
}
