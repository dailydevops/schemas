namespace NetEvolve.Schemas.Xml.Reader.Pipeline;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Buffers;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Input.Decoding;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Reader.Declaration;
using NetEvolve.Schemas.Xml.Reader.EntityInput;

/// <summary>
/// The composed reader for complete in-memory input (design #108, AP5 and AP9): the stages run in a fixed order, decode
/// (bytes only, with the encoding found by detection and confirmed by the declaration), normalize line ends, declaration,
/// tokenize, resolve references, and namespaces, and <see cref="Pump{TSink}"/> pushes the events into the sink.
/// </summary>
/// <remarks>
/// The options and their limits reach every stage. A <see cref="ReadOnlySpan{T}"/> input is copied (char) or decoded (byte)
/// at creation because a span cannot outlive the call; a <see cref="ReadOnlyMemory{T}"/> of chars is read in place and must
/// stay unchanged until the first <see cref="Pump{TSink}"/> returns. A decoding error is reported after the events of the
/// characters that decoded before it, unless the characters hold an earlier error. Limitations: the input is complete
/// (chunked and async input are XML-17, <c>ReadOnlySequence</c> input is XML-56); a decoding error reports the offset of the
/// undecodable sequence in the decoded characters and no line or column; the document type declaration is rejected
/// (<c>XML2001</c>) unless <see cref="XmlReaderOptions.DtdProcessing"/> is set, which parses the declarations of the
/// internal subset (XML-14) and expands the references to the internal general entities it declares (XML-15); the external
/// subset, the external parameter entities, and the external general entities that content references are read only with the
/// internal option <c>ExternalAccess</c> (XML-20, XML-62), through its resolver and its flags. Not thread-safe. Dispose the
/// reader to return its buffers.
/// </remarks>
public sealed class XmlPipelineReader : IXmlReader, IXmlPositionSource, IDisposable
{
    private const int DecodeChunkLength = 16_384;

    private readonly XmlParser _parser;
    private readonly PooledBuffer<char>? _owned;
    private readonly XmlDecodingError _pending;
    private readonly XmlInputEncoding? _byteEncoding;
    private readonly int _byteOrderMarkLength;
    private readonly DtdDoctypeHandler? _doctype;
    private readonly string? _documentBaseUri;
    private XmlDiagnostic? _diagnostic;

    private XmlPipelineReader(
        XmlReaderOptions options,
        ReadOnlyMemory<char> characters,
        PooledBuffer<char>? owned,
        XmlDecodingError pending,
        XmlInputEncoding? byteEncoding = null,
        int byteOrderMarkLength = 0
    )
    {
        _byteEncoding = byteEncoding;
        _byteOrderMarkLength = byteOrderMarkLength;
        _owned = owned;
        _pending = pending;
        _documentBaseUri = options.BaseUri;
        _doctype = options.DtdProcessing
            ? new DtdDoctypeHandler(
                options.Limits,
                options.ExternalAccess,
                options.BaseUri,
                options.NameEdition,
                options.RecordDeclarationFacts
            )
            : null;
        _parser = new XmlParser(
            options.Limits,
            _doctype,
            _doctype is null ? null : new XmlEntityInputStack(options.Limits, _doctype),
            options.Xml11Processing,
            options.XmlId,
            options.NameEdition,
            stripByteOrderMark: byteEncoding is null,
            referencePath: options.ReferencePath
        );
        // Decoding stopped past the document limit: the parser reports that limit at the character that crosses it, as for chars.
        _parser.Feed(characters, pending.Code is null || ReferenceEquals(pending.Code, XmlErrorCodes.XML1101));
    }

    /// <inheritdoc />
    public XmlPosition Position => _parser.Position;

    /// <inheritdoc />
    public XmlPosition TokenStart => _parser.EventPosition;

    XmlPosition IXmlPositionSource.Current => _parser.EventPosition;

    /// <inheritdoc />
    public XmlDiagnostic? Diagnostic => _diagnostic ?? _parser.Diagnostic;

    /// <summary>Gets the declarations of the document type declaration, <see langword="null"/> without one or when <see cref="XmlReaderOptions.DtdProcessing"/> is off.</summary>
    internal DtdDeclarations? Declarations => _doctype?.Declarations;

    /// <summary>Gets the base URI of the entity whose text is being read: the document base URI, or inside an external entity the base URI of that entity.</summary>
    internal string? BaseUri => _doctype is null ? _documentBaseUri : _parser.EntityBaseUri;

    /// <summary>Creates a reader over a copy of the characters.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPipelineReader Create(ReadOnlySpan<char> input, XmlReaderOptions? options = null)
    {
        var owned = new PooledBuffer<char>(input.Length);
        owned.Append(input);
        return new XmlPipelineReader(options ?? XmlReaderOptions.Default, owned.WrittenMemory, owned, default);
    }

    // A reader without input: the characters are handed to PumpBorrowed, which reads them in place during that call.
    internal static XmlPipelineReader CreateForBorrowedChars(XmlReaderOptions? options = null) =>
        new(options ?? XmlReaderOptions.Default, default, null, default);

    // Reads the whole document from characters that the caller keeps alive and unchanged for this call.
    internal XmlReadStatus PumpBorrowed<TSink>(ReadOnlySpan<char> document, ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
        => _parser.PumpBorrowed(document, ref sink);

    /// <summary>Creates a reader that decodes the bytes; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPipelineReader Create(ReadOnlySpan<byte> input, XmlReaderOptions? options = null)
    {
        options ??= XmlReaderOptions.Default;
        // No encoding yields more characters than bytes, so the buffer does not grow; growth would rent a larger array each time, and
        // one above the pool limit is a fresh allocation. Decoding stops one chunk past the document limit, which bounds the size.
        // The byte count is a loose upper bound (up to 4x for UTF-16 or UCS-4); the limit is capped first so the sum cannot overflow.
        var owned = new PooledBuffer<char>(
            (int)
                Math.Min(
                    input.Length,
                    Math.Min(options.Limits.MaxDocumentCharacters, long.MaxValue - DecodeChunkLength)
                        + DecodeChunkLength
                )
        );
        var pending = Decode(
            input,
            options.Limits.MaxDocumentCharacters,
            owned,
            options.EncodingResolver,
            out var encoding,
            out var bomLength
        );
        return new XmlPipelineReader(options, owned.WrittenMemory, owned, pending, encoding, bomLength);
    }

    /// <summary>Creates a reader over the characters, which are read in place.</summary>
    /// <param name="input">The document; it must stay unchanged until the first <see cref="Pump{TSink}"/> returns.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPipelineReader CreateFromMemory(ReadOnlyMemory<char> input, XmlReaderOptions? options = null) =>
        new(options ?? XmlReaderOptions.Default, input, null, default);

    /// <summary>Creates a reader that decodes the bytes; the encoding follows XML 1.0 Appendix F and the declaration.</summary>
    /// <param name="input">The document.</param>
    /// <param name="options">The options, <see langword="null"/> for <see cref="XmlReaderOptions.Default"/>.</param>
    /// <returns>The reader.</returns>
    public static XmlPipelineReader CreateFromMemory(ReadOnlyMemory<byte> input, XmlReaderOptions? options = null) =>
        Create(input.Span, options);

    /// <inheritdoc />
    public XmlReadStatus Pump<TSink>(ref TSink sink)
        where TSink : IXmlSink
#if NET9_0_OR_GREATER
            ,
            allows ref struct
#endif
    {
        var status = _parser.Pump(ref sink);
        if (status == XmlReadStatus.Error && _parser.Diagnostic is { } found)
        {
            _diagnostic = found.WithByteOffset(ResolveByteOffset(found.Position.CharOffset));
        }

        if (status == XmlReadStatus.NeedMoreData && _pending.Code is not null)
        {
            // The characters before the decoding error ended without an error of their own.
            _diagnostic = new XmlDiagnostic(_pending.Code, _parser.Position, _pending.ByteOffset);
            return XmlReadStatus.Error;
        }

        return status;
    }

    // The decoded characters are kept, so the byte offset follows from the bytes the characters before the target take in the encoding.
    // ponytail: encodings without a fixed width per character (Shift_JIS, EUC-JP, ISO-2022-JP, EBCDIC code pages and hook-resolved
    // ones) report no offset here; the stream and sequence readers resolve those by decoding again.
    private long? ResolveByteOffset(long charOffset)
    {
        if (_byteEncoding is not { } encoding || _owned is null || charOffset > _owned.Length)
        {
            return null;
        }

        var before = _owned.WrittenSpan.Slice(0, (int)charOffset);
        long? count = encoding switch
        {
            XmlInputEncoding.Utf8 => Encoding.UTF8.GetByteCount(before.ToString()),
            XmlInputEncoding.Utf16LittleEndian or XmlInputEncoding.Utf16BigEndian => 2L * before.Length,
            XmlInputEncoding.Ucs4Order1234
            or XmlInputEncoding.Ucs4Order4321
            or XmlInputEncoding.Ucs4Order2143
            or XmlInputEncoding.Ucs4Order3412 => 4L * CodePoints(before),
            XmlInputEncoding.Iso88591
            or XmlInputEncoding.UsAscii
            or XmlInputEncoding.Ebcdic
            or XmlInputEncoding.Cp037
            or XmlInputEncoding.Cp500
            or XmlInputEncoding.Cp1047 => before.Length,
            _ => null,
        };
        return _byteOrderMarkLength + count;
    }

    private static int CodePoints(ReadOnlySpan<char> text)
    {
        var count = 0;
        foreach (var c in text)
        {
            if (!char.IsLowSurrogate(c))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Returns the buffers.</summary>
    public void Dispose()
    {
        _parser.Dispose();
        _owned?.Dispose();
    }

    // Decodes with the detected encoding, then again with the declared one when it differs; returns the error that stopped decoding.
    private static XmlDecodingError Decode(
        ReadOnlySpan<byte> input,
        long maxCharacters,
        PooledBuffer<char> output,
        Func<string, Encoding?>? resolver,
        out XmlInputEncoding? encoding,
        out int byteOrderMarkLength
    )
    {
        encoding = null;
        _ = XmlEncodingDetector.TryDetect(input, true, out var detection);
        byteOrderMarkLength = detection.BomLength;
        if (!XmlInputDecoder.TryCreate(detection, out var decoder, out var error, resolver: resolver))
        {
            return error;
        }

        var failure = DecodeAll(decoder!, input, maxCharacters, output);
        var declared = XmlDeclarationParser.Parse(output.WrittenSpan, XmlDeclarationKind.Xml);
        var detected = decoder!.Encoding;
        if (!decoder.TryConfirmDeclaration(declared.IsValid ? declared.Encoding : default, out error))
        {
            output.Clear();
            return error;
        }

        encoding = decoder.Encoding;
        if (decoder.Encoding == detected)
        {
            return failure;
        }

        output.Clear();
        return DecodeAll(decoder, input, maxCharacters, output);
    }

    private static XmlDecodingError DecodeAll(
        XmlInputDecoder decoder,
        ReadOnlySpan<byte> input,
        long maxCharacters,
        PooledBuffer<char> output
    )
    {
        var offset = 0;
        while (true)
        {
            var take = Math.Min(DecodeChunkLength, input.Length - offset);
            var isFinal = offset + take >= input.Length;
            if (!decoder.TryDecode(input.Slice(offset, take), isFinal, output, out var error))
            {
                return error;
            }

            // The parser reports the limit at the character that crosses it; decoding stops once it is crossed.
            if (output.Length > maxCharacters)
            {
                return new XmlDecodingError(XmlErrorCodes.XML1101, 0);
            }

            if (isFinal)
            {
                return default;
            }

            offset += take;
        }
    }
}
