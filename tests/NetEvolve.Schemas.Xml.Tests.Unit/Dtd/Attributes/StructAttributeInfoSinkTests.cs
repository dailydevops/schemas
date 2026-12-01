namespace NetEvolve.Schemas.Xml.Tests.Unit.Dtd.Attributes;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Input.Sequence;
using NetEvolve.Schemas.Xml.Reader.Pipeline;
using NetEvolve.Schemas.Xml.Tests.Unit.Input.Sequence;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>A struct sink wrapped in <see cref="XmlAttributeInfoStructSink{TSink}"/> receives the attribute info event and keeps its state.</summary>
public class StructAttributeInfoSinkTests
{
    private const string Document =
        "<!DOCTYPE a [<!ATTLIST a x ID #IMPLIED y CDATA \"d\">]><a x=\"i1\" xmlns:p=\"urn:p\"><b/></a>";

    [Test]
    public async Task Pump_WrappedStructSink_ReceivesAttributeInfoAndKeepsState()
    {
        using var reader = XmlPipelineReader.Create(Document.AsSpan(), AttributeHarness.DtdOn);
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());

        var status = reader.Pump(ref wrapper);

        await Assert.That(status).IsEqualTo(XmlReadStatus.Completed);
        await Assert.That(wrapper.Sink.Attributes).IsEqualTo(2);
        await Assert.That(wrapper.Sink.Namespaces).IsEqualTo(1);
        await Assert.That(wrapper.Sink.Infos).IsEqualTo(3);
        await Assert.That(wrapper.Sink.Defaulted).IsEqualTo(1);
        await Assert.That(wrapper.Sink.Ids).IsEqualTo(1);
        await Assert.That(wrapper.Sink.Elements).IsEqualTo(2);
        await Assert.That(wrapper.Sink.Ended).IsTrue();
    }

    [Test]
    public async Task Pump_WrappedStructSinkWithoutDtd_ReceivesNoAttributeInfo()
    {
        using var reader = XmlPipelineReader.Create("<a x=\"1\"/>".AsSpan());
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());

        _ = reader.Pump(ref wrapper);

        await Assert.That(wrapper.Sink.Attributes).IsEqualTo(1);
        await Assert.That(wrapper.Sink.Infos).IsEqualTo(0);
    }

    [Test]
    public async Task Pump_PlainStructSink_StillReceivesNoAttributeInfo()
    {
        using var reader = XmlPipelineReader.Create(Document.AsSpan(), AttributeHarness.DtdOn);
        var sink = new CountingStructSink();

        _ = reader.Pump(ref sink);

        await Assert.That(sink.Attributes).IsEqualTo(2);
        await Assert.That(sink.Infos).IsEqualTo(0);
    }

    [Test]
    public async Task Pump_WrappedStructSinkOverSequence_ReceivesAttributeInfo()
    {
        using var reader = XmlSequenceReader.Create(
            SequenceBuilder.Whole(Document.ToCharArray()),
            AttributeHarness.DtdOn
        );
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());

        _ = reader.Pump(ref wrapper);

        await Assert.That(wrapper.Sink.Infos).IsEqualTo(3);
    }

    [Test]
    public async Task Names_WrappedSink_ForwardsTheNameTableOfTheInnerSink()
    {
        var inner = new CountingStructSink();
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(inner);

        await Assert.That(wrapper.Names).IsSameReferenceAs(inner.Names);
    }

    [Test]
    public async Task Forwarding_WrappedSink_ForwardsEveryEventToTheInnerSink()
    {
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());
        var name = default(XmlName);
        var position = default(XmlPosition);
        var declaration = default(XmlDeclaration);
        var doctype = default(XmlDoctypeInfo);
        var info = default(ValidationAttributeInfo);

        wrapper.StartDocument(in declaration);
        wrapper.StartElement(name, position);
        wrapper.NamespaceDeclaration(default, default);
        wrapper.Attribute(name, "v");
        wrapper.AttributeInfo(in info);
        wrapper.EndAttributes();
        wrapper.Text("t", XmlTextKind.Text);
        wrapper.Comment("c");
        wrapper.ProcessingInstruction(default, "d");
        wrapper.Doctype(in doctype);
        wrapper.EndElement(name);
        wrapper.EndDocument();

        await Assert.That(wrapper.Sink.Other).IsEqualTo(7);
        await Assert.That(wrapper.Sink.Infos).IsEqualTo(1);
        await Assert.That(wrapper.Sink.Ended).IsTrue();
    }

    [Test]
    public async Task Copy_WrappedSink_SharesTheInnerState()
    {
        var wrapper = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());
        var copy = wrapper;

        copy.Sink.Infos = 7;

        await Assert.That(wrapper.Sink.Infos).IsEqualTo(7);
    }

    [Test]
    public async Task Equality_WrappersOverTheSameOrDifferentSinks_ComparesTheSharedSink()
    {
        var first = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());
        var copy = first;
        var other = new XmlAttributeInfoStructSink<CountingStructSink>(new CountingStructSink());
        var unset = default(XmlAttributeInfoStructSink<CountingStructSink>);

        await Assert.That(first == copy).IsTrue();
        await Assert.That(first != other).IsTrue();
        await Assert.That(first.Equals(copy)).IsTrue();
        await Assert.That(first.Equals((object)other)).IsFalse();
        await Assert.That(first.Equals((object)copy)).IsTrue();
        await Assert.That(first.Equals("x")).IsFalse();
        await Assert.That(first.GetHashCode()).IsEqualTo(copy.GetHashCode());
        await Assert.That(unset.GetHashCode()).IsEqualTo(0);
        await Assert.That(unset == default).IsTrue();
    }

    private struct CountingStructSink : IXmlAttributeInfoSink
    {
        public int Attributes;
        public int Namespaces;
        public int Infos;
        public int Defaulted;
        public int Ids;
        public int Elements;
        public int Other;
        public bool Ended;

        public XmlNameTable Names { get; } = new SpanInterningNameTable(XmlReaderLimits.Default.MaxDistinctNames);

        public CountingStructSink() { }

        public void StartDocument(in XmlDeclaration declaration) => Other++;

        public void EndDocument() => Ended = true;

        public void StartElement(XmlName name, XmlPosition position) => Elements++;

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri) => Namespaces++;

        public void Attribute(XmlName name, ReadOnlySpan<char> value) => Attributes++;

        public void AttributeInfo(in ValidationAttributeInfo attribute)
        {
            Infos++;
            Defaulted += attribute.IsSpecified ? 0 : 1;
            Ids += attribute.DeclaredType == DtdAttributeType.Id ? 1 : 0;
        }

        public void EndAttributes() => Other++;

        public void EndElement(XmlName name) => Other++;

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => Other++;

        public void Comment(ReadOnlySpan<char> text) => Other++;

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) => Other++;

        public void Doctype(in XmlDoctypeInfo doctype) => Other++;
    }
}
