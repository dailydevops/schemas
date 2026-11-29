namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Xml.Model;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The construction instructions in the content of a property (second slice of #855): they build temporary trees into the content of the
/// finding, and the text of the property stays the string value of the constructed items.
/// </summary>
public class PropertyConstructionContentTests
{
    private const string Xsl = " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private sealed class ContentSink : ISchematronReportSink
    {
        internal List<string> Texts { get; } = [];

        internal List<string> Holders { get; } = [];

        public void Begin(in SchematronRunInfo info) { }

        public void ActivePattern(in SchematronPatternEvent pattern) { }

        public void FiredRule(in SchematronRuleEvent rule) { }

        public void ErrorOccurred(in SchematronErrorEvent errorEvent) { }

        public void Finish(in SchematronRunSummary summary) { }

        public void Finding(in SchematronFinding finding)
        {
            for (var i = 0; i < finding.Properties.Count; i++)
            {
                Texts.Add(finding.Properties.TextAt(i));
                var content = finding.Properties.ContentAt(i);
                if (content is not null)
                {
                    Holders.Add(HolderText(content));
                }
            }
        }
    }

    private static string HolderText(IFindingContent content)
    {
        using var tree = new XmlTreeBuilder();
        tree.StartDocument(default);
        var name = tree.Names.Intern(string.Empty, "holder", string.Empty);
        tree.StartElement(name, default);
        content.WriteAttributes(tree);
        tree.EndAttributes();
        content.WriteChildren(tree);
        tree.EndElement(name);
        tree.EndDocument();
        return NodeDump.Of(tree.Complete().Document.FirstChild);
    }

    private static (ContentSink Sink, ValidationResult Result) Run(string property, string instance = "<a id=\"7\"/>")
    {
        var schema = Wrap(
            "<properties><property id=\"p\">"
                + property
                + "</property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Xsl
        );
        var sink = new ContentSink();
        var result = Validate(Build(schema).WithReportSink(sink), instance);
        return (sink, result);
    }

    [Test]
    public async Task Element_InAProperty_BuildsTheElementIntoTheContent()
    {
        var (sink, _) = Run("<xsl:element name=\"e\"><xsl:value-of select=\"@id\"/></xsl:element>");

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
        await Assert.That(sink.Holders.Single()).Contains("<e xmlns='http://purl.oclc.org/dsdl/schematron'>7</e>");
    }

    [Test]
    public async Task LiteralText_AndXslText_JoinTheText()
    {
        var (sink, _) = Run("a<xsl:text>b</xsl:text>c");

        await Assert.That(sink.Texts).IsEquivalentTo(["abc"]);
    }

    [Test]
    public async Task Attribute_InAProperty_BecomesAHolderAttribute()
    {
        var (sink, _) = Run("<xsl:attribute name=\"k\">v</xsl:attribute>");

        await Assert.That(sink.Texts).IsEquivalentTo(["v"]);
        await Assert.That(sink.Holders.Single()).Contains("k='v'");
    }

    [Test]
    public async Task Comment_InAProperty_IsBuiltIntoTheContent()
    {
        var (sink, _) = Run("<xsl:comment>c</xsl:comment>");

        await Assert.That(sink.Holders.Single()).Contains("<!--c-->");
    }

    [Test]
    public async Task ProcessingInstruction_InAProperty_IsBuiltIntoTheContent()
    {
        var (sink, _) = Run("<xsl:processing-instruction name=\"t\">d</xsl:processing-instruction>");

        await Assert.That(sink.Holders.Single()).Contains("<?t d?>");
    }

    [Test]
    public async Task Copy_InAProperty_CopiesTheContextNodeShallow()
    {
        var (sink, _) = Run("<xsl:copy><xsl:value-of select=\"@id\"/></xsl:copy>");

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
        await Assert.That(sink.Holders.Single()).Contains("<a>7</a>");
    }

    [Test]
    public async Task Attribute_AfterAChildNode_DropsTheProperty()
    {
        var (sink, result) = Run("<xsl:element name=\"e\"/><xsl:attribute name=\"k\">v</xsl:attribute>");

        await Assert.That(sink.Texts).IsEmpty();
        await Assert.That(result.Issues.Any(i => i.Constraint == "XTDE0410")).IsTrue();
    }

    [Test]
    public async Task LiteralResultElement_InAProperty_BuildsTheElementIntoTheContent()
    {
        var (sink, _) = Run("<x:e xmlns:x=\"urn:x\" k=\"{@id}\">t</x:e>");

        await Assert.That(sink.Texts).IsEquivalentTo(["t"]);
        await Assert
            .That(sink.Holders.Single())
            .Contains("<x:e xmlns='http://purl.oclc.org/dsdl/schematron' xmlns:x='urn:x' k='7'>t</x:e>");
    }
}
