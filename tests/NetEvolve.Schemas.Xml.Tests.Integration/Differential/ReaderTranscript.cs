namespace NetEvolve.Schemas.Xml.Tests.Integration.Differential;

using System.Globalization;
using System.Text;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Declarations;
using NetEvolve.Schemas.Xml.Input.Stream;
using NetEvolve.Schemas.Xml.Reader.Core;
using NetEvolve.Schemas.Xml.Reader.EntityInput;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>
/// Reads one input and writes down everything a caller can observe (#2457): every sink event with its names and text, the
/// token start and the position as seen inside the callback, the final status, the diagnostic, and the position afterwards.
/// Two transcripts of the same input and chunking are equal exactly when the two runs cannot be told apart.
/// </summary>
/// <remarks>
/// An exception that leaves the reader is written down by its type, so that both runs are still compared. Characters go to
/// <see cref="XmlParser"/> through a struct sink, bytes go to <see cref="XmlPipelineReader"/> (whole input) or to
/// <see cref="XmlStreamReader{TSink}"/> (chunked) through a class sink.
/// </remarks>
internal static class ReaderTranscript
{
    /// <summary>The seed of the random chunk sizes: both runs of a case see the same chunk edges.</summary>
    private const int ChunkSeed = 2457;

    /// <summary>Describes a chunk size of <see cref="Chars"/> and <see cref="Bytes"/> for a test label.</summary>
    /// <param name="chunkSize">The chunk size.</param>
    /// <returns>The description.</returns>
    internal static string Chunking(int chunkSize) =>
        chunkSize switch
        {
            0 => "whole",
            < 0 => $"seeded random chunks up to {-chunkSize}",
            _ => $"chunks of {chunkSize}",
        };

    /// <summary>Reads characters; <paramref name="chunkSize"/> zero feeds the whole input at once.</summary>
    /// <param name="xml">The document.</param>
    /// <param name="chunkSize">The number of characters per feed, zero for one feed, a negative value for feeds of a seeded random length from one to its magnitude.</param>
    /// <param name="options">The options, with the path under test chosen by <c>WithReferencePath</c>.</param>
    /// <returns>The transcript.</returns>
    internal static StringBuilder Chars(string xml, int chunkSize, XmlReaderOptions options)
    {
        var recorder = new Recorder(options.Limits);
        var doctype = options.DtdProcessing
            ? new DtdDoctypeHandler(options.Limits, options.ExternalAccess, options.BaseUri, options.NameEdition)
            : null;
        using var parser = new XmlParser(
            options.Limits,
            doctype,
            doctype is null ? null : new XmlEntityInputStack(options.Limits, doctype),
            options.Xml11Processing,
            options.XmlId,
            options.NameEdition,
            referencePath: options.ReferencePath
        );
        recorder.Position = () => parser.Position;
        recorder.TokenStart = () => parser.TokenStart;
        try
        {
            var sink = new StructSink(recorder);
#pragma warning disable CA5394 // Chunk edges for a test, not security.
            var random = chunkSize < 0 ? new Random(ChunkSeed) : null;
            var status = XmlReadStatus.NeedMoreData;
            for (var i = 0; status == XmlReadStatus.NeedMoreData && (i < xml.Length || i == 0); )
            {
                var step =
                    random is not null ? random.Next(1, 1 - chunkSize)
                    : chunkSize > 0 ? chunkSize
                    : Math.Max(xml.Length, 1);
#pragma warning restore CA5394
                var length = Math.Min(step, xml.Length - i);
                parser.Feed(xml.AsMemory(i, length), i + length >= xml.Length);
                status = parser.Pump(ref sink);
                i += step;
            }

            recorder.End(status, parser.Diagnostic);
        }
#pragma warning disable CA1031 // Any exception is an observation of the run and is compared like an event.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            recorder.Threw(exception);
        }

        return recorder.Log;
    }

    /// <summary>Reads bytes; <paramref name="chunkSize"/> zero reads the whole input, any other value is the buffer size of the stream reader.</summary>
    /// <param name="bytes">The document.</param>
    /// <param name="chunkSize">The buffer size of the stream reader, zero for the in-memory reader; a negative value is the buffer size of a stream reader whose stream returns reads of a seeded random length from one byte to its magnitude, so the chunk edges move.</param>
    /// <param name="options">The options, with the path under test chosen by <c>WithReferencePath</c>.</param>
    /// <returns>The transcript.</returns>
    internal static StringBuilder Bytes(byte[] bytes, int chunkSize, XmlReaderOptions options)
    {
        var recorder = new Recorder(options.Limits);
        try
        {
            if (chunkSize <= 0)
            {
                using var reader = XmlPipelineReader.Create(bytes.AsSpan(), options);
                recorder.Position = () => reader.Position;
                recorder.TokenStart = () => reader.TokenStart;
                recorder.End(reader.Pump(ref recorder), reader.Diagnostic);
            }
            else
            {
                using var stream =
                    chunkSize < 0 ? new RandomReadStream(bytes, ChunkSeed) : new MemoryStream(bytes, writable: false);
                using var reader = new XmlStreamReader<Recorder>(stream, recorder, options, Math.Abs(chunkSize));
                recorder.Position = () => reader.Position;
                recorder.TokenStart = () => reader.TokenStart;
                recorder.End(reader.Read(), reader.Diagnostic);
            }
        }
#pragma warning disable CA1031 // Any exception is an observation of the run and is compared like an event.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            recorder.Threw(exception);
        }

        return recorder.Log;
    }

    /// <summary>Describes the first difference of two transcripts, <see langword="null"/> when they are equal.</summary>
    /// <param name="reference">The transcript of the reference path.</param>
    /// <param name="candidate">The transcript of the path under test.</param>
    /// <returns>The offset of the first difference with the text around it on both sides, or <see langword="null"/>.</returns>
    internal static string? Difference(StringBuilder reference, StringBuilder candidate)
    {
        if (reference.Equals(candidate))
        {
            return null;
        }

        var a = reference.ToString();
        var b = candidate.ToString();
        var at = 0;
        while (at < a.Length && at < b.Length && a[at] == b[at])
        {
            at++;
        }

        return $"first difference at {at}: reference [{Around(a, at)}] candidate [{Around(b, at)}]";
    }

    private static string Around(string text, int at)
    {
        var start = Math.Max(0, at - 60);
        var builder = new StringBuilder();
        foreach (var c in text.AsSpan(start, Math.Min(text.Length, at + 60) - start))
        {
            _ = c is < ' ' or > '~'
                ? builder.Append("\\u").Append(((int)c).ToString("X4", CultureInfo.InvariantCulture))
                : builder.Append(c);
        }

        return builder.ToString();
    }

    private sealed class Recorder(XmlReaderLimits limits) : IXmlSink
    {
        internal StringBuilder Log { get; } = new();

        internal Func<XmlPosition>? Position { get; set; }

        internal Func<XmlPosition>? TokenStart { get; set; }

        public XmlNameTable Names { get; } = new SpanInterningNameTable(limits.MaxDistinctNames);

        public void StartDocument(in XmlDeclaration declaration) =>
            Event("SD")
                .Text(declaration.Version)
                .Text(declaration.Encoding)
                .Text(declaration.Standalone is { } standalone ? (standalone ? "yes" : "no") : string.Empty)
                .Where();

        public void EndDocument() => Event("ED").Where();

        public void StartElement(XmlName name, XmlPosition position) => Event("SE").Name(name).At(position).Where();

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) =>
            Event("NS").Text(Names.GetString(prefix)).Text(Names.GetString(uri)).Where();

        public void Attribute(XmlName name, ReadOnlySpan<char> value) => Event("AT").Name(name).Text(value).Where();

        public void EndAttributes() => Event("EA").Where();

        public void EndElement(XmlName name) => Event("EE").Name(name).Where();

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) =>
            Event("TX").Text(kind.ToString()).Text(text).Where();

        public void Comment(ReadOnlySpan<char> text) => Event("CM").Text(text).Where();

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
            Event("PI").Text(Names.GetString(target)).Text(data).Where();

        public void Doctype(in XmlDoctypeInfo doctype) =>
            Event("DT")
                .Text(doctype.Name)
                .Text(doctype.PublicId)
                .Text(doctype.SystemId)
                .Text(doctype.InternalSubset)
                .Where();

        internal void End(XmlReadStatus status, XmlDiagnostic? diagnostic)
        {
            _ = Event("END").Text(status.ToString());
            if (diagnostic is not null)
            {
                _ = Text(diagnostic.Code.Alias)
                    .At(diagnostic.Position)
                    .Text((diagnostic.ByteOffset?.ToString(CultureInfo.InvariantCulture) ?? "-").AsSpan())
                    .Text(diagnostic.EntityDepth.ToString(CultureInfo.InvariantCulture))
                    .Text(diagnostic.InnermostEntityName ?? "-");
            }

            _ = At(Position!());
        }

        internal void Threw(Exception exception) => Event("THREW").Text(exception.GetType().FullName);

        private Recorder Event(string kind)
        {
            _ = Log.Append('\n').Append(kind);
            return this;
        }

        // The length comes first, so that no text can imitate the fields that follow it.
        private Recorder Text(ReadOnlySpan<char> text)
        {
            _ = Log.Append('|').Append(text.Length).Append(':').Append(text);
            return this;
        }

        private Recorder Name(XmlName name) =>
            Text(Names.GetString(name.Prefix))
                .Text(Names.GetString(name.Local))
                .Text(Names.GetString(name.NamespaceUri));

        private Recorder At(XmlPosition position)
        {
            _ = Log.Append('@')
                .Append(position.Line)
                .Append(':')
                .Append(position.Column)
                .Append(':')
                .Append(position.CharOffset);
            return this;
        }

        // What the sink sees when it asks the reader during the callback.
        private void Where() => At(TokenStart!()).At(Position!());
    }

    // A stream whose reads return a seeded random number of bytes, so the stream reader meets the chunk edges at other places.
    private sealed class RandomReadStream(byte[] bytes, int seed) : MemoryStream(bytes, writable: false)
    {
#pragma warning disable CA5394 // Chunk edges for a test, not security.
        private readonly Random _random = new(seed);

        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, count > 0 ? _random.Next(1, count + 1) : 0);

        public override int Read(Span<byte> buffer) =>
            base.Read(buffer.Slice(0, buffer.IsEmpty ? 0 : _random.Next(1, buffer.Length + 1)));
#pragma warning restore CA5394
    }

    // The parser is generic over the sink: a struct sink takes the other instantiation of the pump.
    private readonly struct StructSink(Recorder recorder) : IXmlSink
    {
        public XmlNameTable Names => recorder.Names;

        public void StartDocument(in XmlDeclaration declaration) => recorder.StartDocument(in declaration);

        public void EndDocument() => recorder.EndDocument();

        public void StartElement(XmlName name, XmlPosition position) => recorder.StartElement(name, position);

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => recorder.NamespaceDeclaration(prefix, uri);

        public void Attribute(XmlName name, ReadOnlySpan<char> value) => recorder.Attribute(name, value);

        public void EndAttributes() => recorder.EndAttributes();

        public void EndElement(XmlName name) => recorder.EndElement(name);

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => recorder.Text(text, kind);

        public void Comment(ReadOnlySpan<char> text) => recorder.Comment(text);

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
            recorder.ProcessingInstruction(target, data);

        public void Doctype(in XmlDoctypeInfo doctype) => recorder.Doctype(in doctype);
    }
}
