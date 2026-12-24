namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>capture</c> attribute of <c>xsl:accumulator-rule</c> under <c>xslt4</c> (#2909, XSLT 4.0 draft, section capturing-accumulators):
/// a rule with <c>phase="end"</c> and <c>capture="yes"</c> that matches an element is evaluated with a snapshot copy of the element.
/// Under <c>xslt3</c> the attribute is ignored as before.
/// </summary>
public class CapturingAccumulatorTests
{
    private const string Xsl =
        "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:map=\"http://www.w3.org/2005/xpath-functions/map\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private const string Document = "<doc v=\"1\"><h2>one</h2><p/><h2>two</h2></doc>";

    private static string Rule(string attributes, string select = ".") =>
        "<xsl:accumulator name=\"h\" initial-value=\"()\">"
        + $"<xsl:accumulator-rule match=\"h2\" {attributes} select=\"{select}\"/></xsl:accumulator>";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            $"<ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/>{declarations}<pattern><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );

    private static async Task Check(string declarations, string test, string binding = "xslt4")
    {
        var result = Validate(Build(Schema(binding, declarations, test)), Document);

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Capture_WithoutEndPhase_IsXTSE3355()
    {
        var failure = BuildFailure(Schema("xslt4", Rule("capture=\"yes\""), "true()"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3355")).IsTrue();
    }

    [Test]
    public async Task Capture_WithStartPhase_IsXTSE3355()
    {
        var failure = BuildFailure(Schema("xslt4", Rule("phase=\"start\" capture=\"yes\""), "true()"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE3355")).IsTrue();
    }

    [Test]
    public async Task Capture_WithAValueThatIsNotABoolean_IsXTSE0020()
    {
        var failure = BuildFailure(Schema("xslt4", Rule("phase=\"end\" capture=\"maybe\""), "true()"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0020")).IsTrue();
    }

    [Test]
    public async Task Capture_Yes_EvaluatesTheRuleWithACopyOfTheElement() =>
        await Check(
            Rule("phase=\"end\" capture=\"yes\""),
            "not(accumulator-after('h') is h2[2]) and deep-equal(accumulator-after('h'), h2[2])"
        );

    [Test]
    [Arguments("true")]
    [Arguments("1")]
    [Arguments(" yes ")]
    public async Task Capture_AnyTrueSpelling_CopiesTheElement(string value) =>
        await Check(Rule($"phase=\"end\" capture=\"{value}\""), "not(accumulator-after('h') is h2[2])");

    [Test]
    public async Task Capture_Copy_KeepsTheAncestorsWithTheirAttributes() =>
        await Check(
            Rule("phase=\"end\" capture=\"yes\""),
            "accumulator-after('h')/parent::doc/@v = '1' and empty(accumulator-after('h')/parent::doc/p)"
        );

    [Test]
    [Arguments("capture=\"no\"")]
    [Arguments("capture=\"false\"")]
    [Arguments("")]
    public async Task Capture_NotSet_KeepsTheMatchedElement(string capture) =>
        await Check(Rule($"phase=\"end\" {capture}"), "accumulator-after('h') is h2[2]");

    [Test]
    public async Task Capture_OnANodeThatIsNotAnElement_HasNoEffect() =>
        await Check(
            "<xsl:accumulator name=\"h\" initial-value=\"()\">"
                + "<xsl:accumulator-rule match=\"h2/text()\" phase=\"end\" capture=\"yes\" select=\".\"/></xsl:accumulator>",
            "accumulator-after('h') is h2[2]/text()"
        );

    [Test]
    public async Task Capture_BuildsAGlossaryMapOfCopies() =>
        await Check(
            "<xsl:accumulator name=\"g\" initial-value=\"map{}\">"
                + "<xsl:accumulator-rule match=\"h2\" phase=\"end\" capture=\"yes\" select=\"map:put($value, string(.), .)\"/></xsl:accumulator>",
            "count(map:keys(accumulator-after('g'))) = 2 and not(accumulator-after('g')?two is h2[2])"
        );

    [Test]
    public async Task Xslt3_Capture_IsIgnored() =>
        await Check(Rule("capture=\"yes\""), "accumulator-after('h') is h2[2]", "xslt3");
}
