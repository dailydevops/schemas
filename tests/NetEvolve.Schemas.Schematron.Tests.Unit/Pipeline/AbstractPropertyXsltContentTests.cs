namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Collections.Generic;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The parameters of an abstract pattern are substituted in the attribute values of the XSLT content of a property (#1595), per
/// instance, so two instances with different values read different expressions.
/// </summary>
public class AbstractPropertyXsltContentTests
{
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

    private const string Schema =
        "<properties><property id=\"p\">v=<xsl:value-of select=\"$thing\"/>"
        + "<xsl:if test=\"$thing\"><!--c--><?pi d?><xsl:text>;</xsl:text><xsl:value-of select=\"concat('[', $thing, ']')\"/></xsl:if></property></properties>"
        + "<pattern abstract=\"true\" id=\"abs\"><rule context=\"$ctx\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>"
        + "<pattern is-a=\"abs\"><param name=\"ctx\" value=\"a\"/><param name=\"thing\" value=\"@x\"/></pattern>"
        + "<pattern is-a=\"abs\"><param name=\"ctx\" value=\"b\"/><param name=\"thing\" value=\"@y\"/></pattern>";

    [Test]
    public async Task ValueOf_InAnAbstractPattern_SubstitutesTheParametersPerInstance()
    {
        var sink = new TextSink();
        _ = Validate(
            Build(Wrap(Schema, " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"")).WithReportSink(sink),
            "<r><a x=\"1\" y=\"2\"/><b x=\"3\" y=\"4\"/></r>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["v=1;[1]", "v=4;[4]"]);
    }

    [Test]
    public async Task ValueOf_WithoutParameterReference_IsSharedAcrossInstances()
    {
        var sink = new TextSink();
        _ = Validate(
            Build(
                    Wrap(
                        "<properties><property id=\"p\">v=<xsl:value-of select=\"@x\"/> $5</property></properties>"
                            + "<pattern abstract=\"true\" id=\"abs\"><rule context=\"$ctx\"><assert test=\"false()\" properties=\"p\">Failed.</assert></rule></pattern>"
                            + "<pattern is-a=\"abs\"><param name=\"ctx\" value=\"a\"/></pattern>",
                        " xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\""
                    )
                )
                .WithReportSink(sink),
            "<a x=\"1\"/>"
        );

        await Assert.That(sink.Texts).IsEquivalentTo(["v=1 $5"]);
    }
}
