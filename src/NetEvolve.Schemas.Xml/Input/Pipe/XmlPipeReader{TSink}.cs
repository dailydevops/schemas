#if NET
namespace NetEvolve.Schemas.Xml.Input.Pipe;

using System;
using System.IO.Pipelines;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Stream;

/// <summary>
/// Reads a <see cref="PipeReader"/> asynchronously into a sink (#75): a thin adapter over <see cref="XmlStreamReader{TSink}"/>, so a pipe
/// caller gets the events, positions, errors, and limits of the stream path without a second reader.
/// </summary>
/// <remarks>
/// <para>
/// The type exists on <c>net10.0</c> and <c>net11.0</c> only. <c>System.IO.Pipelines</c> is part of the shared framework there, and
/// <c>netstandard2.0</c> would need a package reference, so the type is compiled out of that target (<c>#if NET</c>) and the public surface of
/// the library differs by exactly this type per target framework.
/// </para>
/// <para>
/// The pipe is read until its writer completes (or the first error), every <see cref="ReadResult"/> is consumed and advanced, and a document
/// may be split at any byte boundary between reads. A cancellation of the token, or a completion of the pipe with an exception, ends the
/// read with that exception and leaves the reader unusable, as for a stream. Limitation: the bytes pass through the read buffer of the
/// stream adapter (one copy per byte, the same as <c>PipeReader.AsStream()</c> with the stream reader); decoding straight from the
/// segments of the read result is an internal optimization that does not change this surface. The sink is kept in a field and is read by
/// reference through <see cref="Sink"/>. Not thread-safe.
/// </para>
/// </remarks>
/// <typeparam name="TSink">The sink type, a class or a mutable struct.</typeparam>
public sealed class XmlPipeReader<TSink> : IDisposable, IAsyncDisposable
    where TSink : IXmlSink
{
    private readonly XmlStreamReader<TSink> _reader;

    /// <summary>Initializes a new instance of the <see cref="XmlPipeReader{TSink}"/> class.</summary>
    /// <param name="reader">The pipe to read from its current position.</param>
    /// <param name="sink">The sink that receives the events.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="leaveOpen"><see langword="true"/> to leave the pipe reader uncompleted on dispose, <see langword="false"/> to complete it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="reader"/> or <paramref name="sink"/> is <see langword="null"/>.</exception>
    public XmlPipeReader(PipeReader reader, TSink sink, XmlReaderOptions? options = null, bool leaveOpen = true)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(sink);

        // The adapter stream completes the pipe reader on disposal unless it was told to leave it open; the stream reader owns the adapter.
        _reader = new XmlStreamReader<TSink>(reader.AsStream(leaveOpen), sink, options, leaveOpen: false);
    }

    /// <summary>Gets the sink by reference; read it after <see cref="ReadAsync"/> returned.</summary>
    public ref TSink Sink => ref _reader.Sink;

    /// <summary>Gets the position after the last event that was pumped.</summary>
    public XmlPosition Position => _reader.Position;

    /// <summary>Gets the error, <see langword="null"/> unless <see cref="ReadAsync"/> returned <see cref="XmlReadStatus.Error"/>.</summary>
    public XmlDiagnostic? Diagnostic => _reader.Diagnostic;

    /// <summary>Reads the pipe until its writer completes, or until the first error, and pushes the events into the sink.</summary>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns><see cref="XmlReadStatus.Completed"/> or <see cref="XmlReadStatus.Error"/>; a further call returns the same status.</returns>
    /// <exception cref="OperationCanceledException">The token was canceled; the reader is unusable afterwards.</exception>
    /// <exception cref="ObjectDisposedException">The reader is disposed.</exception>
    /// <exception cref="InvalidOperationException">A read is running, or an earlier read ended by cancellation or by an exception of the pipe.</exception>
    public ValueTask<XmlReadStatus> ReadAsync(CancellationToken cancellationToken = default) =>
        _reader.ReadAsync(cancellationToken);

    /// <summary>Returns the buffers and, unless the pipe reader was left open, completes it.</summary>
    public void Dispose() => _reader.Dispose();

    /// <summary>Returns the buffers and, unless the pipe reader was left open, completes it.</summary>
    /// <returns>A task that completes when the pipe reader is completed.</returns>
    public ValueTask DisposeAsync() => _reader.DisposeAsync();
}
#endif
