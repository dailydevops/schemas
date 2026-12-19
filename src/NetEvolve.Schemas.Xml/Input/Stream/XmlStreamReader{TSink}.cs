namespace NetEvolve.Schemas.Xml.Input.Stream;

using System;
using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Input.Decoding;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Reader.Declaration;
using NetEvolve.Schemas.Xml.Reader.EntityInput;

/// <summary>
/// Reads a <see cref="System.IO.Stream"/> asynchronously into a sink (design #108, AP5): an async fill loop reads bytes into a pooled
/// buffer, the strict decoder turns them into characters, and the chunks feed the resumable parser, so a stream caller
/// gets the same events as the span path without a second parser.
/// </summary>
/// <remarks>
/// The adapter holds no tokenizer logic. It follows the feeder rule of AP2: after the parser needs more data, reading continues until at
/// least <c>max(bufferSize, 2 x pending tail)</c> decoded characters are ready or the stream ends, so work and copying stay linear
/// even for a stream that returns one byte per read. A token larger than the buffer waits in the carry of the parser, bounded by the
/// limits of the options. The encoding follows XML 1.0 Appendix F and the declaration like <c>XmlPipelineReader</c>: the first bytes stay
/// until the declaration is known (bounded by <see cref="XmlReaderLimits.MaxXmlDeclarationLength"/>), then they are decoded with the
/// confirmed encoding. A decoding error is reported after the events of the characters that decoded before it, unless the characters hold an
/// earlier error. The sink is kept in a field so a mutable struct sink keeps its state across awaits; read it by reference
/// through <see cref="Sink"/>. Every buffer returns to its pool when <see cref="ReadAsync"/> ends, by completion, parse error, cancellation, or
/// fault; a token that is already canceled throws before anything is rented, and after a cancellation or fault during a read the reader is unusable. The stream is read until its end (or the first error) and is only disposed by
/// <see cref="Dispose"/> or <see cref="DisposeAsync"/> when the reader owns it. Limitations: the buffers of the
/// parser come from the shared pool; <c>ReadOnlySequence</c> input is XML-56. Not thread-safe.
/// </remarks>
/// <typeparam name="TSink">The sink type, a class or a mutable struct.</typeparam>
public sealed class XmlStreamReader<TSink> : IDisposable, IAsyncDisposable
    where TSink : IXmlSink
{
    private const int DefaultBufferSize = 4096;

    private enum State : byte
    {
        Idle,
        Running,
        Finished,
        Faulted,
        Disposed,
    }

    private readonly System.IO.Stream _stream;
    private readonly bool _leaveOpen;
    private readonly XmlReaderLimits _limits;
    private readonly Func<string, Encoding?>? _encodingResolver;
    private readonly int _bufferSize;
    private readonly ArrayPool<byte> _bytePool;
    private readonly ArrayPool<char> _charPool;
    private readonly XmlParser _parser;
    private readonly DtdDoctypeHandler? _doctype;
    private TSink _sink;
    private byte[]? _bytes;
    private PooledBuffer<char>? _chars;
    private XmlInputDecoder? _decoder;
    private XmlErrorCode? _decodeError;
    private long _decodeOffset;
    private XmlByteWindow _window;
    private XmlDiagnostic? _diagnostic;
    private XmlReadStatus _status;
    private long _fed;
    private State _state;
    private bool _released;
    private bool _disposePending;
    private bool _sync;

    /// <summary>Initializes a new instance of the <see cref="XmlStreamReader{TSink}"/> class.</summary>
    /// <param name="stream">The stream to read from its current position; it must be readable.</param>
    /// <param name="sink">The sink that receives the events.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="bufferSize">The size of the read buffer and the least number of characters per chunk fed to the parser, at least one.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the stream open on <see cref="Dispose"/>, <see langword="false"/> to dispose it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> or <paramref name="sink"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="bufferSize"/> is less than one.</exception>
    public XmlStreamReader(
        System.IO.Stream stream,
        TSink sink,
        XmlReaderOptions? options = null,
        int bufferSize = DefaultBufferSize,
        bool leaveOpen = true
    )
        : this(stream, sink, options, bufferSize, leaveOpen, null, null) { }

    // The pools are a seam of the tests: a tracking pool proves that every rented buffer returns.
    internal XmlStreamReader(
        System.IO.Stream stream,
        TSink sink,
        XmlReaderOptions? options,
        int bufferSize,
        bool leaveOpen,
        ArrayPool<byte>? bytePool,
        ArrayPool<char>? charPool
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentOutOfRangeException.ThrowIfLessThan(bufferSize, 1);

        options ??= XmlReaderOptions.Default;
        _stream = stream;
        _sink = sink;
        _leaveOpen = leaveOpen;
        _limits = options.Limits;
        _encodingResolver = options.EncodingResolver;
        _bufferSize = bufferSize;
        _bytePool = bytePool ?? ArrayPool<byte>.Shared;
        _charPool = charPool ?? ArrayPool<char>.Shared;
        var doctype = options.DtdProcessing
            ? new DtdDoctypeHandler(
                _limits,
                options.ExternalAccess,
                options.BaseUri,
                options.NameEdition,
                options.RecordDeclarationFacts
            )
            : null;
        _doctype = doctype;
        _parser = new XmlParser(
            _limits,
            doctype,
            doctype is null ? null : new XmlEntityInputStack(_limits, doctype),
            options.Xml11Processing,
            options.XmlId,
            options.NameEdition,
            stripByteOrderMark: false,
            referencePath: options.ReferencePath
        );
    }

    /// <summary>Gets the sink by reference; read it after <see cref="ReadAsync"/> returned.</summary>
    public ref TSink Sink => ref _sink;

    /// <summary>Gets the position after the last event that was pumped.</summary>
    public XmlPosition Position => _parser.Position;

    // The base URI of the entity whose text is being read; used by the tree loader.
    internal string? EntityBaseUri => _parser.EntityBaseUri;

    /// <summary>Gets the position of the first character of the last pumped token, which the validating sink reports for the events that carry none.</summary>
    internal XmlPosition TokenStart => _parser.EventPosition;

    /// <summary>Gets the error, <see langword="null"/> unless <see cref="ReadAsync"/> returned <see cref="XmlReadStatus.Error"/>.</summary>
    public XmlDiagnostic? Diagnostic => _diagnostic ?? _parser.Diagnostic;

    /// <summary>Reads the stream to its end, or until the first error, and pushes the events into the sink.</summary>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns><see cref="XmlReadStatus.Completed"/> or <see cref="XmlReadStatus.Error"/>; a further call returns the same status.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled; the reader is unusable afterwards.</exception>
    /// <exception cref="ObjectDisposedException">The reader is disposed.</exception>
    /// <exception cref="InvalidOperationException">A read is running, or an earlier read ended by cancellation or by an exception of the stream.</exception>
    public async ValueTask<XmlReadStatus> ReadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        switch (_state)
        {
            case State.Finished:
                return _status;
            case State.Disposed:
                throw Disposed();
            case State.Running:
            case State.Faulted:
                throw new InvalidOperationException(
                    "The reader is already reading, or an earlier read ended by cancellation or by an exception."
                );
            default:
                break;
        }

        _state = State.Running;
        // The external subset and the external entities are loaded inside this read and observe its token.
        _doctype?.Token = cancellationToken;

        try
        {
            _status = await ReadCoreAsync(cancellationToken).ConfigureAwait(false);
            _state = State.Finished;
            return _status;
        }
        catch
        {
            _state = State.Faulted;
            throw;
        }
        finally
        {
            Release();
            if (_disposePending)
            {
                // Dispose ran while this read was running: the buffers and the stream were still in use then.
                _state = State.Disposed;
                if (!_leaveOpen)
                {
#if NETSTANDARD2_0
                    _stream.Dispose();
#else
                    await _stream.DisposeAsync().ConfigureAwait(false);
#endif
                }
            }
        }
    }

    /// <summary>Reads the stream synchronously to its end, or until the first error, and pushes the events into the sink.</summary>
    /// <returns><see cref="XmlReadStatus.Completed"/> or <see cref="XmlReadStatus.Error"/>; a further call returns the same status.</returns>
    /// <remarks>The stream is read with <see cref="System.IO.Stream.Read(byte[], int, int)"/> only; its asynchronous read is never called.</remarks>
    /// <exception cref="ObjectDisposedException">The reader is disposed.</exception>
    /// <exception cref="InvalidOperationException">A read is running, or an earlier read ended by an exception.</exception>
    public XmlReadStatus Read()
    {
        // Set only when this call starts the read; a second call while one runs must not switch the running read.
        _sync = _state == State.Idle;
        var pending = ReadAsync(CancellationToken.None);
        Debug.Assert(pending.IsCompleted, "A synchronous read never suspends.");
#pragma warning disable VSTHRD002 // The task is complete: the synchronous mode never suspends.
        return pending.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
    }

    /// <summary>Returns the buffers and, unless the stream was left open, disposes the stream.</summary>
    public void Dispose()
    {
        if (_state == State.Disposed || DeferWhileRunning())
        {
            return;
        }

        _state = State.Disposed;
        Release();
        if (!_leaveOpen)
        {
            _stream.Dispose();
        }
    }

    /// <summary>Returns the buffers and, unless the stream was left open, disposes the stream asynchronously.</summary>
    /// <returns>A task that completes when the stream is disposed.</returns>
    public ValueTask DisposeAsync()
    {
        if (_state == State.Disposed || DeferWhileRunning())
        {
            return default;
        }

        _state = State.Disposed;
        Release();
        if (_leaveOpen)
        {
            return default;
        }

#if NETSTANDARD2_0
        // Stream has no asynchronous disposal on this target.
        _stream.Dispose();
        return default;
#else
        return _stream.DisposeAsync();
#endif
    }

    // A running read still uses the buffers and the stream: the read releases them when it ends.
    private bool DeferWhileRunning()
    {
        if (_state != State.Running)
        {
            return false;
        }

        _disposePending = true;

        return true;
    }

    private static ObjectDisposedException Disposed() => new(nameof(XmlStreamReader<TSink>));

    private async ValueTask<XmlReadStatus> ReadCoreAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _bytes = _bytePool.Rent(_bufferSize);
        _chars = new PooledBuffer<char>(_bufferSize, _charPool);

        var ended = await StartAsync(cancellationToken).ConfigureAwait(false);
        if (!ended && _decodeError is null)
        {
            // The first pump sees a buffer of characters like every later one (AP2), not only the head bytes.
            ended = await FillAsync(cancellationToken).ConfigureAwait(false);
        }

        while (true)
        {
            var status = Step(ended);
            if (status != XmlReadStatus.NeedMoreData)
            {
                return status;
            }

            if (_decodeError is not null)
            {
                // The characters before the decoding error ended without an error of their own.
                _diagnostic = new XmlDiagnostic(_decodeError, _parser.Position, _decodeOffset);
                return XmlReadStatus.Error;
            }

            ended = await FillAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    // Reads the first bytes until the encoding and the declaration are known, then decodes them. Returns whether the stream ended.
    private async ValueTask<bool> StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var head = new PooledBuffer<byte>(Math.Max(_bufferSize, 4), _bytePool);
        while (true)
        {
            var read = await ReadBytesAsync(cancellationToken).ConfigureAwait(false);
            var ended = read == 0;
            head.Append(new ReadOnlySpan<byte>(_bytes, 0, read));
            if ((ended || head.Length >= 4) && TryDecideEncoding(head.WrittenSpan, ended))
            {
                return ended;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    // The declaration is read from a probe decoding of the bytes so far; a declaration that is still incomplete asks for more bytes.
    // The bytes are then decoded again from the first one with the confirmed encoding, like the pipeline reader does.
    private bool TryDecideEncoding(ReadOnlySpan<byte> head, bool ended)
    {
        var characters = _chars!;
        if (
            !XmlHeadProbe.TryProbe(
                head,
                ended,
                XmlDeclarationKind.Xml,
                characters,
                _limits.MaxXmlDeclarationLength,
                _encodingResolver,
                out var detection,
                out var declared,
                out var error
            )
        )
        {
            return false;
        }

        if (error.Code is not null)
        {
            Fail(error);
            return true;
        }

        _ = XmlInputDecoder.TryCreate(detection, out var decoder, out _, resolver: _encodingResolver);
        _decoder = decoder;
        if (!decoder!.TryConfirmDeclaration(declared.IsValid ? declared.Encoding : default, out error))
        {
            characters.Clear();
            Fail(error);
            return true;
        }

        characters.Clear();
        _window.Begin(decoder.Capture(), _bytePool);
        if (!decoder!.TryDecode(head, ended, characters, out error))
        {
            Fail(error);
        }

        _window.Record(head, characters.Length, decoder.Capture());
        return true;
    }

    // Reads and decodes until enough characters are pending; returns whether the stream ended or decoding stopped on an error.
    private async ValueTask<bool> FillAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var characters = _chars!;
        var tail = Math.Max(0, _fed - _parser.Position.CharOffset);
        var wanted = Math.Max(_bufferSize, 2 * tail);
        while (characters.Length < wanted)
        {
            var read = await ReadBytesAsync(cancellationToken).ConfigureAwait(false);
            var chunk = new ReadOnlySpan<byte>(_bytes, 0, read);
            var decoded = _decoder!.TryDecode(chunk, read == 0, characters, out var error);
            _window.Record(chunk, _fed + characters.Length, _decoder.Capture());
            if (!decoded)
            {
                Fail(error);
                return true;
            }

            if (read == 0)
            {
                return true;
            }

            cancellationToken.ThrowIfCancellationRequested();
        }

        return false;
    }

    private ValueTask<int> ReadBytesAsync(CancellationToken cancellationToken) =>
        _sync
#pragma warning disable CA1849, VSTHRD103 // The synchronous mode exists to avoid the asynchronous read.
            ? new ValueTask<int>(_stream.Read(_bytes!, 0, _bufferSize))
#pragma warning restore CA1849, VSTHRD103
            :
#if NETSTANDARD2_0
            new(_stream.ReadAsync(_bytes!, 0, _bufferSize, cancellationToken));
#else
            _stream.ReadAsync(_bytes.AsMemory(0, _bufferSize), cancellationToken);
#endif

    // Feeds the pending characters to the parser and pumps; the parser copies what it keeps, so the buffer is reused.
    private XmlReadStatus Step(bool ended)
    {
        var characters = _chars!;
        _parser.Feed(characters.WrittenMemory, ended && _decodeError is null);
        _fed += characters.Length;
        var status = _parser.Pump(ref _sink);
        characters.Clear();
        if (status == XmlReadStatus.Error)
        {
            // The window still holds the bytes of the error: resolve before anything is dropped.
            var found = _parser.Diagnostic;
            if (found is not null)
            {
                _diagnostic = found.WithByteOffset(_window.Resolve(_decoder, found.Position.CharOffset));
            }
        }
        else
        {
            _window.Trim(_parser.Position.CharOffset);
        }

        return status;
    }

    private void Fail(XmlDecodingError error)
    {
        _decodeError = error.Code;
        _decodeOffset = error.ByteOffset;
    }

    private void Release()
    {
        if (_released)
        {
            return;
        }

        _released = true;
        var bytes = _bytes;
        _bytes = null;
        if (bytes is not null)
        {
            _bytePool.Return(bytes, clearArray: true);
        }

        _chars?.Dispose();
        _chars = null;
        _window.Dispose();
        _parser.Dispose();
    }
}
