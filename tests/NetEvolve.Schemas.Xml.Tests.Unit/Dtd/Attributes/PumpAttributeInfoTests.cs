namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Attributes;

using System;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Dtd.Validation.Pipeline;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.Xml.Reader.Pipeline;

/// <summary>Pumping a document model reports the declaration facts of its attributes to an attribute info sink (#880).</summary>
public class PumpAttributeInfoTests
{
    private static XmlDocumentTree Load(string declarations, string element) =>
        XmlDocumentLoader.Load($"<!DOCTYPE a [{declarations}]>{element}".AsSpan(), AttributeHarness.DtdOn);

    [Test]
    public async Task Pump_ClassInfoSink_ReceivesTypeAndSpecifiedFlag()
    {
        var tree = Load("<!ATTLIST a i ID #IMPLIED d NMTOKEN \"v\">", "<a i=\"n1\" u=\"x\"/>");
        var sink = new InfoRecordingSink();

        XmlTreePump.Pump(tree.Document, sink);

        await Assert.That(sink.Dump).Contains("@i=n1{Id}");
        await Assert.That(sink.Dump).Contains("@u=x{-}");
        await Assert.That(sink.Dump).Contains("@d=v{NmToken!}");
        await Assert.That(sink.InfoNames).IsEquivalentTo(["i", "u", "d"]);
        await Assert.That(sink.InfoValues).IsEquivalentTo(["n1", "x", "v"]);
    }

    [Test]
    public async Task Pump_PrefixedAttribute_RebuildsTheNameAsWritten()
    {
        var tree = Load(string.Empty, "<a xmlns:p=\"urn:p\" p:k=\"1\"/>");
        var sink = new InfoRecordingSink();

        XmlTreePump.Pump(tree.Document, sink);

        await Assert.That(sink.InfoNames).IsEquivalentTo(["p:k"]);
    }

    [Test]
    public async Task Pump_StructSinkWrapper_ReceivesTheFacts()
    {
        var tree = Load("<!ATTLIST a i ID #IMPLIED>", "<a i=\"n1\"/>");
        var sink = new XmlAttributeInfoStructSink<CountingStructSink>(default);

        XmlTreePump.Pump(tree.Document, ref sink);

        await Assert.That(sink.Sink.Count).IsEqualTo(1);
        await Assert.That(sink.Sink.LastType).IsEqualTo(DtdAttributeType.Id);
    }

    [Test]
    public async Task Pump_PlainSink_StillWorks()
    {
        var tree = Load("<!ATTLIST a i ID #IMPLIED>", "<a i=\"n1\"/>");
        using var builder = new XmlTreeBuilder();

        XmlTreePump.Pump(tree.Document, builder);
        var copy = builder.Complete();

        await Assert.That(copy.Document.FirstChild.FirstAttribute.AttributeType).IsEqualTo(DtdAttributeType.Id);
        await Assert.That(copy.Document.FirstChild.FirstAttribute.StringValue).IsEqualTo("n1");
    }

    // The validating sink gets the facts of a pumped model; the reader only supplies the declarations of the document.
    private static int ValidateByPump(string declarations, string element)
    {
        var xml = $"<!DOCTYPE a [{declarations}]>{element}";
        var tree = XmlDocumentLoader.Load(xml.AsSpan(), AttributeHarness.DtdOn);
        using var reader = XmlPipelineReader.Create(
            xml.AsSpan(),
            DtdValidatingPipeline.ReaderOptions(DtdValidationOptions.Default, null, null)
        );
        var probe = new InfoRecordingSink();
        reader.Pump(ref probe);

        var issues = new ValidationIssueCollector(ValidationLimits.Default);
        var sink = new DtdValidatingSink<InfoRecordingSink>(
            reader,
            new InfoRecordingSink(),
            DtdValidatingPipeline.CreateSteps(XmlReaderLimits.Default),
            DtdValidationOptions.Default,
            issues,
            null
        );
        sink.Doctype(default);
        sink.DoctypeDeclarations(reader.Declarations!);
        XmlTreePump.Pump(tree.Document, sink);

        return issues.Count;
    }

    [Test]
    public async Task Pump_IntoValidatingSink_ValidIdIdrefAndNmtoken_ReportsNoIssue()
    {
        var count = ValidateByPump(
            "<!ELEMENT a (b*)><!ELEMENT b EMPTY><!ATTLIST b i ID #IMPLIED r IDREF #IMPLIED t NMTOKEN #IMPLIED>",
            "<a><b i=\"n1\" t=\"x\"/><b r=\"n1\"/></a>"
        );

        await Assert.That(count).IsEqualTo(0);
    }

    [Test]
    public async Task Pump_IntoValidatingSink_DuplicateIdDanglingIdrefAndBadNmtoken_AreReported()
    {
        var count = ValidateByPump(
            "<!ELEMENT a (b*)><!ELEMENT b EMPTY><!ATTLIST b i ID #IMPLIED r IDREF #IMPLIED t NMTOKEN #IMPLIED>",
            "<a><b i=\"n1\"/><b i=\"n1\"/><b r=\"nope\"/><b t=\"a b\"/></a>"
        );

        await Assert.That(count).IsGreaterThanOrEqualTo(3);
    }

    private struct CountingStructSink : IXmlAttributeInfoSink
    {
        private static readonly XmlNameTable Shared = new NetEvolve.Schemas.Xml.Text.NameTable.SpanInterningNameTable(
            XmlReaderLimits.Default.MaxDistinctNames
        );

        public int Count;
        public DtdAttributeType? LastType;

        public readonly XmlNameTable Names => Shared;

        public readonly void StartDocument(in XmlDeclaration declaration) { }

        public readonly void EndDocument() { }

        public readonly void StartElement(XmlName name, XmlPosition position) { }

        public readonly void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public readonly void Attribute(XmlName name, ReadOnlySpan<char> value) { }

        public void AttributeInfo(in ValidationAttributeInfo attribute)
        {
            Count++;
            LastType = attribute.DeclaredType;
        }

        public readonly void EndAttributes() { }

        public readonly void EndElement(XmlName name) { }

        public readonly void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public readonly void Comment(ReadOnlySpan<char> text) { }

        public readonly void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public readonly void Doctype(in XmlDoctypeInfo doctype) { }
    }
}
