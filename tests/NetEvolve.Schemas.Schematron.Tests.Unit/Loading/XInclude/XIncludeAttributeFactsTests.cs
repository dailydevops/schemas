namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Loading;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Contracts;
using NetEvolve.Schemas.Xml.Dtd.Model;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;
using NetEvolve.Schemas.XPath.XInclude;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

/// <summary>The declaration facts of the attributes of the including document survive the resolution (#880).</summary>
public class XIncludeAttributeFactsTests
{
    private static XmlNode LoadWithDtd(string xml) =>
        XmlDocumentLoader.Load(xml.AsSpan(), XmlReaderOptions.Default.WithDtdProcessing(true)).Document;

    private static XmlNode Resolve(string xml, FakeResources resources)
    {
        var problems = new FakeProblemSink();
        var resolver = new XIncludeResolver(resources, ValidationLimits.Default, IncludeProblems.Codes);
        var ok = resolver.TryResolve(LoadWithDtd(xml), RootUri, problems, CancellationToken.None, out var result);
        return ok ? result : throw new InvalidOperationException("The resolution must succeed.");
    }

    [Test]
    public async Task Resolve_IncludingDocumentWithDeclaredAttributes_KeepsTypeAndSpecifiedFlag()
    {
        const string xml =
            $"<!DOCTYPE r [<!ATTLIST e i ID #IMPLIED d NMTOKEN \"v\">]><r xmlns:xi=\"{Xi}\"><e i=\"n1\" u=\"x\"/><xi:include href=\"a.xml\"/></r>";
        var resources = new FakeResources().Add("file:///a/a.xml", "<z/>");

        var result = Resolve(xml, resources);

        var first = result.FirstChild.FirstChild.FirstAttribute;
        await Assert.That(first.AttributeType).IsEqualTo(DtdAttributeType.Id);
        await Assert.That(first.IsSpecified).IsTrue();
        var second = first.NextAttribute;
        await Assert.That(second.AttributeType).IsNull();
        var third = second.NextAttribute;
        await Assert.That(third.StringValue).IsEqualTo("v");
        await Assert.That(third.AttributeType).IsEqualTo(DtdAttributeType.NmToken);
        await Assert.That(third.IsSpecified).IsFalse();
    }

    [Test]
    public async Task Resolve_HeldFallbackAttributes_KeepTypeAndSpecifiedFlag()
    {
        // The xi:include declares a prefix, so the attributes of the top-level fallback element are held until the tag ends.
        const string xml =
            $"<!DOCTYPE r [<!ATTLIST f i ID #IMPLIED d NMTOKEN \"v\">]><r xmlns:xi=\"{Xi}\"><xi:include href=\"missing.xml\" xmlns:p=\"urn:p\"><xi:fallback><f i=\"n1\"/></xi:fallback></xi:include></r>";

        var result = Resolve(xml, new FakeResources());

        var first = result.FirstChild.FirstChild.FirstAttribute;
        await Assert.That(first.AttributeType).IsEqualTo(DtdAttributeType.Id);
        await Assert.That(first.IsSpecified).IsTrue();
        var second = first.NextAttribute;
        await Assert.That(second.StringValue).IsEqualTo("v");
        await Assert.That(second.AttributeType).IsEqualTo(DtdAttributeType.NmToken);
        await Assert.That(second.IsSpecified).IsFalse();
    }

    [Test]
    public async Task NamespaceDeclarationInfo_AfterHeldFallbackAttribute_IsNotAppliedToTheStaleAttribute(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        // The tag of f is flushed with its held attribute; the reader then reports facts for the declaration on g.
        const string xml =
            $"<!DOCTYPE r [<!ATTLIST f i ID #IMPLIED>]><r xmlns:xi=\"{Xi}\"><xi:include href=\"missing.xml\" xmlns:p=\"urn:p\"><xi:fallback><f i=\"n1\"><g xmlns:q=\"urn:q\"/></f></xi:fallback></xi:include></r>";
        var resolver = new XIncludeResolver(new FakeResources(), ValidationLimits.Default, IncludeProblems.Codes);
        using var run = new XIncludeRun(resolver, new FakeProblemSink(), RootUri, null, cancellationToken);
        var sink = new DeclarationInfoSink(run);

        XmlTreePump.Pump(LoadWithDtd(xml), sink);

        await Assert.That(sink.Reported).IsEqualTo(1);
    }

    /// <summary>Reports facts after every namespace declaration, as the reader does when attribute declarations exist.</summary>
    private sealed class DeclarationInfoSink(XIncludeRun run) : IXmlAttributeInfoSink
    {
        public XmlNameTable Names => run.Names;

        public int Reported { get; private set; }

        public void NamespaceDeclaration(XmlSymbol prefix, XmlSymbol uri)
        {
            run.NamespaceDeclaration(prefix, uri);
            if (run.Names.GetString(prefix) == "q")
            {
                Reported++;
                run.AttributeInfo(new ValidationAttributeInfo(default, default, null, true, default));
            }
        }

        public void AttributeInfo(in ValidationAttributeInfo attribute) => run.AttributeInfo(in attribute);

        public void StartDocument(in XmlDeclaration declaration) => run.StartDocument(in declaration);

        public void EndDocument() => run.EndDocument();

        public void StartElement(XmlName name, XmlPosition position) => run.StartElement(name, position);

        public void Attribute(XmlName name, ReadOnlySpan<char> value) => run.Attribute(name, value);

        public void EndAttributes() => run.EndAttributes();

        public void EndElement(XmlName name) => run.EndElement(name);

        public void Text(ReadOnlySpan<char> text, XmlTextKind kind) => run.Text(text, kind);

        public void Comment(ReadOnlySpan<char> text) => run.Comment(text);

        public void ProcessingInstruction(XmlSymbol target, ReadOnlySpan<char> data) =>
            run.ProcessingInstruction(target, data);

        public void Doctype(in XmlDoctypeInfo doctype) => run.Doctype(in doctype);
    }
}
