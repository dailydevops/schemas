namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Attributes;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;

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
