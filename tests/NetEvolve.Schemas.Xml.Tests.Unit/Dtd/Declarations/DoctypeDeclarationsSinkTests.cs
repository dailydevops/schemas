namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Declarations;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Contracts.Fakes;

/// <summary>The reader hands the parsed declarations to a class sink that asks for them, right after the doctype event.</summary>
public class DoctypeDeclarationsSinkTests
{
    private static readonly string[] Expected = ["doctype", "declarations", "start"];

    private sealed class Sink : IXmlDoctypeDeclarationsSink
    {
        private readonly RecordingXmlSink _inner = new();

        public List<string> Order { get; } = [];

        public IDtdDeclarations? Declarations { get; private set; }

        public XmlNameTable Names => _inner.Names;

        public void StartDocument(in XmlDeclaration declaration) { }

        public void EndDocument() { }

        public void StartElement(XmlName name, XmlPosition position) => Order.Add("start");

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) { }

        public void Attribute(XmlName name, ReadOnlySpan<char> value) { }

        public void EndAttributes() { }

        public void EndElement(XmlName name) { }

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) { }

        public void Comment(ReadOnlySpan<char> text) { }

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) { }

        public void Doctype(in XmlDoctypeInfo doctype) => Order.Add("doctype");

        public void DoctypeDeclarations(IDtdDeclarations declarations)
        {
            Order.Add("declarations");
            Declarations = declarations;
        }
    }

    private static Sink Read(string xml, bool dtd = true)
    {
        var sink = new Sink();
        using var reader = XmlPipelineReader.Create(xml.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(dtd));
        _ = reader.Pump(ref sink);
        return sink;
    }

    [Test]
    public async Task Declarations_AreHandedOverOnceAfterTheDoctypeAndBeforeTheRoot()
    {
        var sink = Read("<!DOCTYPE r [<!ENTITY a \"b\">]><r/>");

        await Assert.That(sink.Order).IsEquivalentTo(Expected);
        await Assert.That(sink.Declarations!.Name).IsEqualTo("r");
        await Assert.That(sink.Declarations.GeneralEntities.ContainsKey("a")).IsTrue();
    }

    [Test]
    public async Task Declarations_AreNotHandedOverWithoutADocumentTypeDeclaration()
    {
        var sink = Read("<r/>");

        await Assert.That(sink.Declarations).IsNull();
    }
}
