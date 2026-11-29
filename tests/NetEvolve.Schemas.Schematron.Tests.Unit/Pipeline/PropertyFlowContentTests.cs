namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The flow and variable instructions in the content of a property (#1593): <c>xsl:if</c>, <c>xsl:choose</c>, <c>xsl:for-each</c>,
/// <c>xsl:sequence</c>, and a local <c>xsl:variable</c> in the sequence constructor of one of them.
/// </summary>
public class PropertyFlowContentTests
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

    private static (TextSink Sink, ValidationResult Result) Run(
        string property,
        string instance = "<a id=\"7\"><b>1</b><b>2</b></a>",
        string lets = ""
    )
    {
        var schema = Wrap(
            "<properties><property id=\"p\">"
                + property
                + "</property></properties>"
                + "<pattern><rule context=\"a\">"
                + lets
                + "<assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Xsl
        );
        var sink = new TextSink();
        var result = Validate(Build(schema).WithReportSink(sink), instance);
        return (sink, result);
    }

    [Test]
    public async Task If_InAProperty_RunsTheBodyWhenTheTestIsTrue()
    {
        var (sink, _) = Run("<xsl:if test=\"@id = '7'\">yes</xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo(["yes"]);
    }

    [Test]
    public async Task If_InAProperty_SkipsTheBodyWhenTheTestIsFalse()
    {
        var (sink, _) = Run("<xsl:if test=\"@id = '8'\">yes</xsl:if>");

        await Assert.That(sink.Texts).IsEquivalentTo([""]);
    }

    [Test]
    public async Task Choose_InAProperty_RunsTheFirstTrueBranchOrOtherwise()
    {
        var (first, _) = Run(
            "<xsl:choose><xsl:when test=\"@id = '7'\">one</xsl:when><xsl:otherwise>other</xsl:otherwise></xsl:choose>"
        );
        var (second, _) = Run(
            "<xsl:choose><xsl:when test=\"@id = '8'\">one</xsl:when><xsl:otherwise>other</xsl:otherwise></xsl:choose>"
        );

        await Assert.That(first.Texts).IsEquivalentTo(["one"]);
        await Assert.That(second.Texts).IsEquivalentTo(["other"]);
    }

    [Test]
    public async Task ForEach_InAProperty_RunsTheBodyOnTheItemOfTheIteration()
    {
        var (sink, _) = Run("<xsl:for-each select=\"b\">[<xsl:value-of select=\".\"/>]</xsl:for-each>");

        await Assert.That(sink.Texts).IsEquivalentTo(["[1][2]"]);
    }

    [Test]
    public async Task ForEach_InAProperty_LeavesTheFocusOfTheRuleToTheNextPart()
    {
        var (sink, _) = Run(
            "<xsl:for-each select=\"b\"><xsl:value-of select=\".\"/></xsl:for-each>:<xsl:value-of select=\"@id\"/>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["12:7"]);
    }

    [Test]
    public async Task Sequence_InAProperty_YieldsTheItemsOfTheSelect()
    {
        var (sink, _) = Run("<xsl:sequence select=\"string(@id)\"/>");

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
    }

    [Test]
    public async Task Variable_InAnIf_IsReadByItsSiblings()
    {
        var (sink, _) = Run(
            "<xsl:if test=\"true()\"><xsl:variable name=\"v\" select=\"@id\"/><xsl:value-of select=\"$v\"/></xsl:if>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["7"]);
    }

    [Test]
    public async Task Variable_InAProperty_ShadowsAVariableOfTheRule()
    {
        var (sink, _) = Run(
            "<xsl:if test=\"true()\"><xsl:variable name=\"v\" select=\"'inner'\"/><xsl:value-of select=\"$v\"/></xsl:if>:<xsl:value-of select=\"$v\"/>",
            lets: "<let name=\"v\" value=\"'outer'\"/>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["inner:outer"]);
    }

    [Test]
    public async Task Variable_InAForEach_IsBoundAgainForEveryItem()
    {
        var (sink, _) = Run(
            "<xsl:for-each select=\"b\"><xsl:variable name=\"n\" select=\"number(.) * 10\"/><xsl:value-of select=\"$n\"/>;</xsl:for-each>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["10;20;"]);
    }

    [Test]
    public async Task Variable_BesideAFunctionCall_KeepsItsOwnSlot()
    {
        var schema = Wrap(
            "<xsl:function name=\"f:twice\" xmlns:f=\"urn:f\"><xsl:param name=\"x\"/><xsl:variable name=\"y\" select=\"$x * 2\"/><xsl:sequence select=\"$y\"/></xsl:function>"
                + "<properties><property id=\"p\"><xsl:if test=\"true()\"><xsl:variable name=\"v\" select=\"5\"/>"
                + "<xsl:value-of select=\"f:twice($v)\"/>/<xsl:value-of select=\"$v\"/></xsl:if></property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Xsl + " xmlns:f=\"urn:f\""
        );
        var sink = new TextSink();
        _ = Validate(Build(schema).WithReportSink(sink), "<a/>");

        await Assert.That(sink.Texts).IsEquivalentTo(["10/5"]);
    }

    [Test]
    public async Task ForEach_WithAFailingSelect_FailsTheRun()
    {
        var (sink, result) = Run("<xsl:for-each select=\"$missing\">x</xsl:for-each>");

        await Assert.That(sink.Texts).IsEmpty();
        await Assert.That(result.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task If_WithAFailingTest_FailsTheRun()
    {
        var (_, result) = Run("<xsl:if test=\"error()\">x</xsl:if>");

        await Assert.That(result.Issues.Count).IsGreaterThan(0);
    }
}
