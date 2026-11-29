namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:value-of</c> in the content of a property runs through the XSLT registry (#855): its text joins the text of the property in
/// order with the Schematron inline elements, with the context node of the rule as its focus, also when the schema declares no XSLT module.
/// </summary>
public class PropertyXsltContentTests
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

    private static string Schema(string property, string declarations = "") =>
        Wrap(
            declarations
                + "<properties><property id=\"p\">"
                + property
                + "</property></properties>"
                + "<pattern><rule context=\"a\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>",
            Xsl
        );

    private static (TextSink Sink, ValidationResult Result) Run(string schema, string instance)
    {
        var sink = new TextSink();
        var result = Validate(Build(schema).WithReportSink(sink), instance);
        return (sink, result);
    }

    [Test]
    public async Task ValueOf_WithoutAnyXsltModule_IsRunWithTheRuleContextAsFocus()
    {
        var (sink, result) = Run(Schema("id <xsl:value-of select=\"@id\"/>!"), "<a id=\"7\"/>");

        await Assert.That(sink.Texts).IsEquivalentTo(["id 7!"]);
        await Assert.That(result.Issues.Select(i => i.Message)).IsEquivalentTo(["Failed."]);
    }

    [Test]
    public async Task ValueOf_BetweenSchematronInlineElements_KeepsTheOrder()
    {
        var (sink, _) = Run(
            Schema("n=<value-of select=\"@n\"/> id=<xsl:value-of select=\"@id\"/><emph> e</emph>"),
            "<a n=\"3\" id=\"7\"/>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["n=3 id=7 e"]);
    }

    [Test]
    public async Task ValueOf_WithAGlobalDeclarationInTheSchema_ReadsTheGlobal()
    {
        var (sink, _) = Run(
            Schema("<xsl:value-of select=\"concat($g, @id)\"/>", "<xsl:variable name=\"g\" select=\"'id-'\"/>"),
            "<a id=\"7\"/>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["id-7"]);
    }

    [Test]
    public async Task ValueOf_WithASelectThatFailsToCompile_FailsTheBuild()
    {
        var failure = BuildFailure(Schema("<xsl:value-of select=\"@id[\"/>"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ValueOf_WhoseSelectFailsAtRunTime_DropsTheProperty()
    {
        var (sink, result) = Run(Schema("a <xsl:value-of select=\"error()\"/>"), "<a id=\"7\"/>");

        await Assert.That(sink.Texts).IsEmpty();
        await Assert.That(result.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ValueOf_ReadingAGlobalThatFails_DropsTheProperty()
    {
        var (sink, _) = Run(
            Schema("<xsl:value-of select=\"$g\"/>", "<xsl:variable name=\"g\" select=\"error()\"/>"),
            "<a id=\"7\"/>"
        );

        await Assert.That(sink.Texts).IsEmpty();
    }
}
