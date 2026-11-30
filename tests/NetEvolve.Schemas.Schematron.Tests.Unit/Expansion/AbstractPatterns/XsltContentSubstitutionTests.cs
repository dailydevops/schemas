namespace NetEvolve.Schemas.Schematron.Tests.Unit.Expansion.AbstractPatterns;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Expansion.AbstractPatterns;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.Xml.Model.Traversal;

public class XsltContentSubstitutionTests
{
    [Test]
    public async Task Pump_OfAWholeDocument_ForwardsTheDocumentEventsAndKeepsUnmatchedDollarValues()
    {
        var document = XmlDocumentLoader.Load("<?xml version=\"1.0\"?><r a=\"$x\" b=\"1\"/>".AsSpan()).Document;
        using var builder = new XmlTreeBuilder(null, null);
        var sink = new XsltContentSubstitution.SubstitutingSink(new SubstitutionTable(["y"], ["2"]), builder);

        sink.Doctype(default);
        XmlTreePump.Pump(document, sink);

        await Assert.That(sink.Changed).IsFalse();
        await Assert.That(builder.Complete().Document.IsEmpty).IsFalse();
    }

    [Test]
    public async Task Pump_OfCommentsAndProcessingInstructions_ForwardsThemToTheTree()
    {
        var document = XmlDocumentLoader.Load("<r><!--c--><?p d?></r>".AsSpan()).Document;
        using var builder = new XmlTreeBuilder(null, null);
        var sink = new XsltContentSubstitution.SubstitutingSink(new SubstitutionTable(["y"], ["2"]), builder);

        XmlTreePump.Pump(document, sink);

        await Assert.That(sink.Changed).IsFalse();
        await Assert.That(builder.Complete().Document.IsEmpty).IsFalse();
    }
}
