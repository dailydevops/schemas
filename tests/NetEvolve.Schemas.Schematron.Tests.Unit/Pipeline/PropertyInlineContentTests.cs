namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The Schematron inline elements <c>name</c>, <c>value-of</c>, <c>emph</c>, <c>dir</c>, and <c>span</c> nested in an XSLT instruction
/// of the content of a property (#1594): they are members of the sequence constructor and interleave with the XSLT instructions.
/// </summary>
public class PropertyInlineContentTests
{
    private const string Xsl = " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private sealed class TextSink : ISchematronReportSink
    {
        internal List<string> Texts { get; } = [];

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
            }
        }
    }

    private static TextSink Run(string property, string instance = "<a id=\"7\"><b>1</b><b>2</b></a>")
    {
        var schema = Wrap(
            "<properties><property id=\"p\">"
                + property
                + "</property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Xsl
        );
        var sink = new TextSink();
        _ = Validate(Build(schema).WithReportSink(sink), instance);
        return sink;
    }

    [Test]
    public async Task ValueOf_InAnIf_YieldsTheStringValueOfTheSelect()
    {
        var sink = Run("<xsl:if test=\"true()\"><value-of select=\"@id\"/></xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
    }

    [Test]
    public async Task Name_InAnIf_YieldsTheNameOfTheContextNode()
    {
        var sink = Run("<xsl:if test=\"true()\"><name/></xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo(["a"]);
    }

    [Test]
    public async Task Name_WithAPath_YieldsTheValueOfThePath()
    {
        var sink = Run("<xsl:if test=\"true()\"><name path=\"name(b[1])\"/></xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo(["b"]);
    }

    [Test]
    public async Task Name_InAForEach_YieldsTheNameOfTheItem()
    {
        var sink = Run("<xsl:for-each select=\"b\"><name/>=<value-of select=\".\"/>;</xsl:for-each>");

        await Assert.That(sink.Texts).IsEquivalentTo(["b=1;b=2;"]);
    }

    [Test]
    [Arguments("emph")]
    [Arguments("dir")]
    [Arguments("span")]
    public async Task Formatting_InAnIf_YieldsItsContent(string local)
    {
        ArgumentNullException.ThrowIfNull(local);

        var sink = Run("<xsl:if test=\"true()\"><" + local + ">x<value-of select=\"@id\"/>y</" + local + "></xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo(["x7y"]);
    }

    [Test]
    public async Task TextAndItems_InAnIf_KeepTheirOrder()
    {
        var sink = Run(
            "<xsl:if test=\"true()\">a<value-of select=\"@id\"/>b<name/>c<xsl:value-of select=\"1\"/></xsl:if>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["a7bac1"]);
    }

    [Test]
    public async Task Formatting_WithAnXsltInstructionInside_RunsTheInstruction()
    {
        var sink = Run(
            "<xsl:if test=\"true()\"><emph><xsl:for-each select=\"b\"><value-of select=\".\"/></xsl:for-each></emph></xsl:if>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["12"]);
    }

    [Test]
    public async Task Variable_InAnIf_IsReadByAnInlineElementAndAfterIt()
    {
        var sink = Run(
            "<xsl:if test=\"true()\"><xsl:variable name=\"v\" select=\"@id\"/><emph><value-of select=\"$v\"/></emph>"
                + "<xsl:variable name=\"w\" select=\"1\"/><value-of select=\"$w\"/></xsl:if>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["71"]);
    }

    [Test]
    public async Task ValueOf_InAChoose_YieldsTheBranchThatRuns()
    {
        var sink = Run(
            "<xsl:choose><xsl:when test=\"@id = '8'\">no</xsl:when><xsl:otherwise><value-of select=\"@id\"/></xsl:otherwise></xsl:choose>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
    }

    [Test]
    public async Task Name_OnAnAttributeAndOnAText_YieldsTheNameOrNothing()
    {
        var sink = Run(
            "<xsl:for-each select=\"@id\">[<name/>]</xsl:for-each><xsl:for-each select=\"b[1]/text()\">[<name/>]</xsl:for-each>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["[id][]"]);
    }

    [Test]
    public async Task Name_OnAPrefixedElement_YieldsTheLexicalName()
    {
        var sink = Run("<xsl:for-each select=\"*\"><name/></xsl:for-each>", "<a xmlns:p=\"urn:p\"><p:b/></a>");

        await Assert.That(sink.Texts).IsEquivalentTo(["p:b"]);
    }

    [Test]
    [Arguments("<name path=\"1 +\"/>")]
    [Arguments("<emph><xsl:value-of select=\"1 +\"/></emph>")]
    public async Task InlineElement_WithAnExpressionThatDoesNotCompile_FailsTheBuild(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var schema = Wrap(
            "<properties><property id=\"p\"><xsl:if test=\"true()\">"
                + content
                + "</xsl:if></property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">F</assert></rule></pattern>",
            Xsl
        );

        await Assert.That(BuildFailure(schema)).IsNotNull();
    }

    [Test]
    public async Task ValueOf_WithoutSelect_FailsTheBuild()
    {
        var schema = Wrap(
            "<properties><property id=\"p\"><xsl:if test=\"true()\"><value-of/></xsl:if></property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">F</assert></rule></pattern>",
            Xsl
        );

        var failure = BuildFailure(schema);

        await Assert.That(failure).IsNotNull();
    }
}
