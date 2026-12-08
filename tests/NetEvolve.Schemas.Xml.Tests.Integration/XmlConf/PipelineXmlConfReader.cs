namespace NetEvolve.Schemas.Xml.Tests.Integration.XmlConf;

using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>Reads the document of a case through <see cref="XmlPipelineReader"/> (XML-53).</summary>
/// <remarks>
/// Document type declarations are read with DTD processing on (XML-14), and references to the internal general entities
/// it declares are expanded (XML-15). Limitations: these cases are <see cref="XmlConfObservation.NotImplemented"/> so they
/// never pass by accident: a case that needs namespace processing switched off, and a case whose document is missing from
/// the pinned archive (<c>eduni/namespaces/misc</c>). The external subset and the external parameter entities are read
/// (XML-20) and the external general entities of content (XML-62) through a file resolver that is confined to the suite
/// directory. Attribute defaults are not applied yet (XML-16), so cases that need them stay in the baseline.
/// </remarks>
/// <param name="suiteRoot">The suite root directory.</param>
/// <param name="nameEdition">The XML 1.0 edition whose name rules apply to the read.</param>
internal sealed class PipelineXmlConfReader(string suiteRoot, NameEdition nameEdition = NameEdition.Xml10FifthEdition)
    : IXmlConfReader
{
    // ibm85v01 and ibm87v01 hold names longer than the default MaxNameLength; the harness raises the limit, the default stays.
    private static readonly XmlReaderLimits Limits = XmlReaderLimits.Default.WithMaxNameLength(65_536);

    private readonly DtdValidationOptions _externalAccess = DtdValidationOptions
        .Default.WithResolver(new SandboxedFileSystemResourceResolver(suiteRoot))
        .WithAllowExternalSubset(true)
        .WithAllowExternalGeneralEntities(true)
        .WithAllowExternalParameterEntities(true);

    public async Task<XmlConfObservation> ReadAsync(XmlConfCase xmlConfCase, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!xmlConfCase.Namespaces)
        {
            return XmlConfObservation.NotImplemented;
        }

        var path = Path.Combine(suiteRoot, xmlConfCase.Uri);
        return File.Exists(path)
            ? Observe(await File.ReadAllBytesAsync(path, cancellationToken), new Uri(path).AbsoluteUri)
            : XmlConfObservation.NotImplemented;
    }

    private XmlConfObservation Observe(byte[] bytes, string baseUri)
    {
        var options = XmlReaderOptions
            .Default.WithDtdProcessing(true)
            .WithExternalAccess(_externalAccess)
            .WithBaseUri(baseUri)
            .WithLimits(Limits)
            .WithNameEdition(nameEdition)
            .WithXml11Processing(true);
        using var reader = XmlPipelineReader.Create(bytes.AsSpan(), options);
        var sink = new DiscardingXmlSink();
        return reader.Pump(ref sink) switch
        {
            XmlReadStatus.Completed => XmlConfObservation.Accepted,
            _ => XmlConfObservation.FatalError,
        };
    }

    private sealed class DiscardingXmlSink : IXmlSink
    {
        public XmlNameTable Names { get; } = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);

        public void StartDocument(in XmlDeclaration declaration) { }

        public void EndDocument() { }

        public void StartElement(XmlName name, XmlPosition position) { }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value) { }

        public void EndAttributes() { }

        public void EndElement(XmlName name) { }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) { }
    }
}
