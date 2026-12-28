namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;

using NetEvolve.Schemas.XQuery.Construction.Core;
using static ConstructionTestSupport;

public class ErrorTests
{
    [Test]
    public async Task Attribute_AfterContent_RaisesXqty0024()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Comment("c");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Attribute(sink.N("x"), "1"));

        await Assert.That(ex.Code).IsEqualTo("XQTY0024");
    }

    [Test]
    public async Task Attribute_AfterAnEmptyTextOnly_IsAccepted()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Text("");
        sink.Attribute(sink.N("x"), "1");
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a x=\"1\"></a>");
    }

    [Test]
    public async Task Attribute_WithTheSameExpandedNameTwice_RaisesXqdy0025()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("x", "p", "urn:p"), "1");

        // The prefix differs; the expanded name is the same.
        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Attribute(sink.N("x", "q", "urn:p"), "2"));

        await Assert.That(ex.Code).IsEqualTo("XQDY0025");
    }

    [Test]
    public async Task CopyNode_OfTwoAttributesWithTheSameExpandedName_RaisesXqdy0025()
    {
        var attribute = SourceTree().Child(0).Child(0).FirstAttribute;
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.CopyNode(attribute);

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(attribute));

        await Assert.That(ex.Code).IsEqualTo("XQDY0025");
    }

    [Test]
    public async Task Attribute_FollowedByACopyOfTheSameExpandedName_RaisesXqdy0025()
    {
        var attribute = SourceTree().Child(0).Child(0).FirstAttribute;
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("a", "z", "urn:p"), "0");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.CopyNode(attribute));

        await Assert.That(ex.Code).IsEqualTo("XQDY0025");
    }

    [Test]
    public async Task Attribute_WithTheSameLocalNameInDifferentNamespaces_IsAccepted()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Attribute(sink.N("x"), "1");
        sink.Attribute(sink.N("x", "p", "urn:p"), "2");
        sink.EndElement();

        await Assert.That(sink.Complete().FirstAttribute.NextAttribute.IsEmpty).IsFalse();
    }

    [Test]
    public async Task Attribute_AtDocumentLevel_RaisesXpty0004()
    {
        using var sink = NewSink();
        sink.StartDocument();

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Attribute(sink.N("x"), "1"));

        await Assert.That(ex.Code).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Attribute_NamedXmlns_RaisesXqdy0044()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Attribute(sink.N("xmlns"), "u"));

        await Assert.That(ex.Code).IsEqualTo("XQDY0044");
    }

    [Test]
    public async Task Attribute_InTheXmlnsNamespace_RaisesXqdy0044()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() =>
            sink.Attribute(sink.N("p", "xmlns", "http://www.w3.org/2000/xmlns/"), "u")
        );

        await Assert.That(ex.Code).IsEqualTo("XQDY0044");
    }

    [Test]
    public async Task Element_WithThePrefixXmlns_RaisesXqdy0096()
    {
        using var sink = NewSink();

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.StartElement(sink.N("a", "xmlns", "urn:p")));

        await Assert.That(ex.Code).IsEqualTo("XQDY0096");
    }

    [Test]
    [Arguments("a--b")]
    [Arguments("a-")]
    [Arguments("--")]
    public async Task Comment_WithDoubleHyphenOrTrailingHyphen_RaisesXqdy0072(string content)
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Comment(content));

        await Assert.That(ex.Code).IsEqualTo("XQDY0072");
    }

    [Test]
    public async Task Comment_WithSingleHyphensInside_IsAccepted()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.Comment(" a-b-c ");
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><!-- a-b-c --></a>");
    }

    [Test]
    public async Task ProcessingInstruction_WithClosingDelimiterInContent_RaisesXqdy0026()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.ProcessingInstruction("pi", "x?>y"));

        await Assert.That(ex.Code).IsEqualTo("XQDY0026");
    }

    [Test]
    [Arguments("")]
    [Arguments("1pi")]
    [Arguments("a b")]
    [Arguments("p:q")]
    public async Task ProcessingInstruction_WithAnInvalidTarget_RaisesXqdy0041(string target)
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.ProcessingInstruction(target, "d"));

        await Assert.That(ex.Code).IsEqualTo("XQDY0041");
    }

    [Test]
    [Arguments("xml")]
    [Arguments("XmL")]
    public async Task ProcessingInstruction_WithTheTargetXml_RaisesXqdy0064(string target)
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.ProcessingInstruction(target, "d"));

        await Assert.That(ex.Code).IsEqualTo("XQDY0064");
    }

    [Test]
    public async Task ProcessingInstruction_WithLeadingWhitespaceInContent_DropsIt()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));
        sink.ProcessingInstruction("pi", "  d ");
        sink.EndElement();

        await Assert.That(sink.Complete().Dump()).IsEqualTo("<a><?pi d ?></a>");
    }

    [Test]
    public async Task NodeCountLimit_WhenExceeded_Raises()
    {
        using var sink = NewSink(maxNodeCount: 3);
        sink.StartElement(sink.N("a"));
        sink.Text("t");
        sink.Comment("c");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Comment("d"));

        await Assert.That(ex.Code).IsEqualTo(XQueryConstructionException.NodeCountExceeded);
    }

    [Test]
    public async Task WorkBudget_WhenExhausted_Raises()
    {
        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            WorkBudget = new NetEvolve.Schemas.XPath.Limits.XPathWorkBudget(3),
        };
        using var sink = new XQueryConstructionSink(
            new NetEvolve.Schemas.Xml.Text.NameTable.SpanInterningNameTable(100_000),
            XQueryConstructionOptions.Default,
            context
        );
        sink.StartElement(sink.N("a"));
        sink.Comment("1");
        sink.Comment("2");

        var ex = Assert.Throws<XQueryConstructionException>(() => sink.Comment("3"));

        await Assert.That(ex.Code).IsEqualTo(XQueryConstructionException.WorkBudgetExceeded);
    }

    [Test]
    public async Task Complete_WithAnOpenElement_Throws()
    {
        using var sink = NewSink();
        sink.StartElement(sink.N("a"));

        await Assert.That(() => sink.Complete()).Throws<InvalidOperationException>();
    }
}
