namespace NetEvolve.Schemas.Xml.Model.Loading;

using System;
using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources.Default;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// The one entry for building an <see cref="XmlDocumentTree"/> from every input kind: spans, memory, sequences, and streams
/// of characters or bytes. The entry points are thin adapters over the readers of the input kinds and the shared
/// <see cref="XmlTreeBuilder"/>, so every input kind gives the same tree, the same element positions, and the same
/// error code and position for a malformed document.
/// </summary>
/// <remarks>
/// <para>
/// A malformed document, an unsupported encoding, and an exceeded limit throw <see cref="XmlParseException"/> with the
/// <see cref="XmlDiagnostic"/>; a byte input is decoded by byte order mark and declaration. The options pass through to the
/// reader: its limits, its document type declaration processing, and its name table, which is shared and not frozen when
/// given, and owned and frozen per document when not.
/// </para>
/// <para>
/// The <c>baseUri</c> becomes the document URI of the tree, so the document node reports it as its base URI, and an
/// <c>xml:base</c> attribute resolves against it. An absolute URI also resolves the relative system identifier of the
/// document type declaration; a relative URI is reported as given and resolves nothing. The overloads that take the URI as
/// text accept one of any length; a literal <see langword="null"/> argument binds to the <see cref="Uri"/> overload.
/// </para>
/// <para>
/// Limitations: span inputs load synchronously and a stream loads either way; the stream is read from its current
/// position to its end and is left open; a <see cref="ReadOnlySpan{T}"/> of characters is read in place and one of bytes is decoded during the call, and a
/// <see cref="ReadOnlyMemory{T}"/> and a <see cref="ReadOnlySequence{T}"/> are read during the call only; the notation and
/// unparsed entity declarations of a document type declaration are not added to the tree (#731); the validating load
/// is XML-68 and XML-69; loading from <c>XmlReader</c> or <c>XDocument</c> is XML-18 and the resolver-backed
/// <c>doc()</c> is XP-60.
/// </para>
/// </remarks>
public static class XmlDocumentLoader
{
    /// <summary>Loads a document from characters.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    public static XmlDocumentTree Load(
        ReadOnlySpan<char> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from characters; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree Load(ReadOnlySpan<char> input, XmlReaderOptions? options, string? baseUri) =>
        LoadWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from bytes; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    public static XmlDocumentTree Load(
        ReadOnlySpan<byte> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from bytes; the encoding follows XML 1.0 Appendix F and the declaration; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree Load(ReadOnlySpan<byte> input, XmlReaderOptions? options, string? baseUri) =>
        LoadWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from characters in memory.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    public static XmlDocumentTree LoadFromMemory(
        ReadOnlyMemory<char> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadFromMemoryWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from characters in memory; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree LoadFromMemory(
        ReadOnlyMemory<char> input,
        XmlReaderOptions? options,
        string? baseUri
    ) => LoadFromMemoryWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from bytes in memory; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    public static XmlDocumentTree LoadFromMemory(
        ReadOnlyMemory<byte> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadFromMemoryWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from bytes in memory; the encoding follows XML 1.0 Appendix F and the declaration; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree LoadFromMemory(
        ReadOnlyMemory<byte> input,
        XmlReaderOptions? options,
        string? baseUri
    ) => LoadFromMemoryWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from a sequence of characters.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    public static XmlDocumentTree Load(
        ReadOnlySequence<char> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from a sequence of characters; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree Load(ReadOnlySequence<char> input, XmlReaderOptions? options, string? baseUri) =>
        LoadWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from a sequence of bytes; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    public static XmlDocumentTree Load(
        ReadOnlySequence<byte> input,
        XmlReaderOptions? options = null,
        Uri? baseUri = null
    ) => LoadWithSystemId(input, WithBaseUri(options, baseUri), baseUri?.OriginalString);

    /// <summary>Loads a document from a sequence of bytes; the encoding follows XML 1.0 Appendix F and the declaration; the base URI is given as text.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree Load(ReadOnlySequence<byte> input, XmlReaderOptions? options, string? baseUri) =>
        LoadWithSystemId(input, WithSystemId(options ?? XmlReaderOptions.Default, baseUri), baseUri);

    /// <summary>Loads a document from a stream asynchronously; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="stream">The stream, read from its current position to its end; it must be readable and is left open.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <param name="cancellationToken">The token that cancels the load.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public static ValueTask<XmlDocumentTree> LoadAsync(
        System.IO.Stream stream,
        XmlReaderOptions? options = null,
        Uri? baseUri = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(stream);

        return LoadCoreAsync(
            stream,
            WithBaseUri(options, baseUri),
            baseUri?.OriginalString,
            sync: false,
            cancellationToken
        );
    }

    /// <summary>Loads a document from a stream asynchronously; the encoding follows XML 1.0 Appendix F and the declaration; the base URI is given as text.</summary>
    /// <param name="stream">The stream, read from its current position to its end; it must be readable and is left open.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <param name="cancellationToken">The token that cancels the load.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    [OverloadResolutionPriority(-1)]
    public static ValueTask<XmlDocumentTree> LoadAsync(
        System.IO.Stream stream,
        XmlReaderOptions? options,
        string? baseUri,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(stream);

        options ??= XmlReaderOptions.Default;
        return LoadCoreAsync(stream, WithSystemId(options, baseUri), baseUri, sync: false, cancellationToken);
    }

    /// <summary>Loads a document from a stream synchronously; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="stream">The stream, read from its current position to its end; it must be readable and is left open.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown.</param>
    /// <returns>The tree.</returns>
    /// <remarks>Only <see cref="System.IO.Stream.Read(byte[], int, int)"/> of the stream is called.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    public static XmlDocumentTree Load(System.IO.Stream stream, XmlReaderOptions? options = null, Uri? baseUri = null)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var pending = LoadCoreAsync(
            stream,
            WithBaseUri(options, baseUri),
            baseUri?.OriginalString,
            sync: true,
            CancellationToken.None
        );
        Debug.Assert(pending.IsCompleted, "A synchronous load never suspends.");
#pragma warning disable VSTHRD002 // The task is complete: the synchronous load never suspends.
        return pending.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
    }

    /// <summary>Loads a document from a stream synchronously; the encoding follows XML 1.0 Appendix F and the declaration; the base URI is given as text.</summary>
    /// <param name="stream">The stream, read from its current position to its end; it must be readable and is left open.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <param name="baseUri">The base URI of the document, <see langword="null"/> when unknown; <see cref="Uri"/> and its length limit do not restrict it.</param>
    /// <returns>The tree.</returns>
    /// <remarks>Only <see cref="System.IO.Stream.Read(byte[], int, int)"/> of the stream is called.</remarks>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
    /// <exception cref="XmlParseException">The document is not well formed, uses an unsupported encoding, or exceeds a limit.</exception>
    [OverloadResolutionPriority(-1)]
    public static XmlDocumentTree Load(System.IO.Stream stream, XmlReaderOptions? options, string? baseUri)
    {
        ArgumentNullException.ThrowIfNull(stream);

        options ??= XmlReaderOptions.Default;
        var pending = LoadCoreAsync(
            stream,
            WithSystemId(options, baseUri),
            baseUri,
            sync: true,
            CancellationToken.None
        );
        Debug.Assert(pending.IsCompleted, "A synchronous load never suspends.");
#pragma warning disable VSTHRD002 // The task is complete: the synchronous load never suspends.
        return pending.GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadWithSystemId(
        ReadOnlySpan<char> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlPipelineReader.CreateForBorrowedChars(options);
        using var builder = NewBuilder(options, systemId);
        XmlReadStatus status;
        if (options.DtdProcessing || options.XmlId)
        {
            var sink = builder;
            if (options.DtdProcessing)
            {
                Track(builder, reader);
            }

            status = reader.PumpBorrowed(input, ref sink);
        }
        else
        {
            var sink = new XmlTreeBuilderSink(builder);
            status = reader.PumpBorrowed(input, ref sink);
        }

        return Complete(builder, options, status, reader.Diagnostic);
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadWithSystemId(
        ReadOnlySpan<byte> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlPipelineReader.Create(input, options);
        return Build(reader, options, systemId);
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadFromMemoryWithSystemId(
        ReadOnlyMemory<char> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlPipelineReader.CreateFromMemory(input, options);
        return Build(reader, options, systemId);
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadFromMemoryWithSystemId(
        ReadOnlyMemory<byte> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlPipelineReader.CreateFromMemory(input, options);
        return Build(reader, options, systemId);
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadWithSystemId(
        ReadOnlySequence<char> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlSequenceReader.Create(input, options);
        return Build(reader, options, systemId);
    }

    // The system identifier is carried as a string: System.Uri differs per runtime in length limits and normalization.
    internal static XmlDocumentTree LoadWithSystemId(
        ReadOnlySequence<byte> input,
        XmlReaderOptions options,
        string? systemId
    )
    {
        using var reader = XmlSequenceReader.Create(input, options);
        return Build(reader, options, systemId);
    }

    // Like LoadFromMemory(ReadOnlyMemory<char>), but the URI is the base URI of the tree only: its document URI stays empty (fn:parse-xml).
    internal static XmlDocumentTree LoadFromMemoryWithBaseUri(
        ReadOnlyMemory<char> input,
        XmlReaderOptions options,
        string? baseUri
    )
    {
        options = WithSystemId(options ?? XmlReaderOptions.Default, baseUri);
        using var reader = XmlPipelineReader.CreateFromMemory(input, options);
        return Build(reader, options, null, baseUri);
    }

    // The encoded form of fn:parse-xml: the reader detects the encoding, and the URI is the base URI of the tree only.
    internal static XmlDocumentTree LoadFromMemoryWithBaseUri(
        ReadOnlyMemory<byte> input,
        XmlReaderOptions options,
        string? baseUri
    )
    {
        options = WithSystemId(options ?? XmlReaderOptions.Default, baseUri);
        using var reader = XmlPipelineReader.CreateFromMemory(input, options);
        return Build(reader, options, null, baseUri);
    }

    // An absolute base URI is the base of the relative system identifier of the document type declaration.
    internal static XmlReaderOptions WithSystemId(XmlReaderOptions options, string? systemId) =>
        UriReference.IsAbsolute(systemId) ? options.WithBaseUri(systemId) : options;

    // The DTD reader gets the form that the tree reports, so entity URIs and node base URIs agree. An implicit file path, and a
    // text that RFC 3986 cannot take as a base, are only usable in their AbsoluteUri form.
    internal static XmlReaderOptions WithBaseUri(XmlReaderOptions? options, Uri? baseUri)
    {
        options ??= XmlReaderOptions.Default;
        if (baseUri is null || !baseUri.IsAbsoluteUri)
        {
            return options;
        }

        var written = baseUri.OriginalString;
        return options.WithBaseUri(
            written.StartsWith(baseUri.Scheme + ":", StringComparison.OrdinalIgnoreCase)
            && UriReference.Resolve(string.Empty, written).Uri is not null
                ? written
                : baseUri.AbsoluteUri
        );
    }

    private static async ValueTask<XmlDocumentTree> LoadCoreAsync(
        System.IO.Stream stream,
        XmlReaderOptions options,
        string? baseUri,
        bool sync,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var builder = NewBuilder(options, baseUri);
        if (options.DtdProcessing || options.XmlId)
        {
            using var classReader = new XmlStreamReader<XmlTreeBuilder>(stream, builder, options, leaveOpen: true);
            if (options.DtdProcessing)
            {
                builder.EntityBaseUri = () => classReader.EntityBaseUri;
            }

#pragma warning disable CA1849, VSTHRD103 // The synchronous load exists to avoid the asynchronous read.
            var classStatus = sync
                ? classReader.Read()
                : await classReader.ReadAsync(cancellationToken).ConfigureAwait(false);
#pragma warning restore CA1849, VSTHRD103

            return Complete(builder, options, classStatus, classReader.Diagnostic);
        }

        using var reader = new XmlStreamReader<XmlTreeBuilderSink>(
            stream,
            new XmlTreeBuilderSink(builder),
            options,
            leaveOpen: true
        );
#pragma warning disable CA1849, VSTHRD103
        var status = sync ? reader.Read() : await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
#pragma warning restore CA1849, VSTHRD103

        return Complete(builder, options, status, reader.Diagnostic);
    }

    // A method of its own: a lambda over the reader in the caller would allocate its closure for every load.
    private static void Track(XmlTreeBuilder builder, XmlPipelineReader reader) =>
        builder.EntityBaseUri = () => reader.BaseUri;

    private static XmlDocumentTree Build<TReader>(
        TReader reader,
        XmlReaderOptions options,
        string? systemId,
        string? onlyBaseUri = null
    )
        where TReader : IXmlReader
    {
        using var builder = NewBuilder(options, systemId);
        builder.BaseUriString = onlyBaseUri;
        XmlReadStatus status;
        if (options.DtdProcessing || options.XmlId)
        {
            // Only a sink of a reference type is offered the attribute facts of the declared attributes.
            var sink = builder;
            if (options.DtdProcessing && reader is XmlPipelineReader pipeline)
            {
                builder.EntityBaseUri = () => pipeline.BaseUri;
            }

            status = reader.Pump(ref sink);
        }
        else
        {
            var sink = new XmlTreeBuilderSink(builder);
            status = reader.Pump(ref sink);
        }

        return Complete(builder, options, status, reader.Diagnostic);
    }

    // A table of the options is shared and stays open; without one the document owns a table of the configured size.
    private static XmlTreeBuilder NewBuilder(XmlReaderOptions options, string? baseUri) =>
        new(options.NameTable ?? new SpanInterningNameTable(options.Limits.MaxDistinctNames), baseUri)
        {
            MaxNamespaceRows = options.Limits.MaxNodeCount,
        };

    private static XmlDocumentTree Complete(
        XmlTreeBuilder builder,
        XmlReaderOptions options,
        XmlReadStatus status,
        XmlDiagnostic? diagnostic
    )
    {
        if (status != XmlReadStatus.Completed)
        {
            throw new XmlParseException(diagnostic!);
        }

        var tree = builder.Complete();
        if (options.NameTable is null)
        {
            tree.Names.Freeze();
        }

        return tree;
    }
}
