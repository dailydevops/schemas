namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The XQuery engine at the level 4.0 behind the runner seam, on a hand-written catalog fragment; no network.</summary>
public class Qt4Xq40EngineTests
{
    private static CaseOutcome Run(string query, string assertion, XQueryVersion level)
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            ("set", $"<test-case name=\"c1\"><test><![CDATA[{query}]]></test><result>{assertion}</result></test-case>")
        );

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];
        return Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, level)).Outcome;
    }

    [Test]
    [Arguments(XQueryVersion.V31, CaseOutcome.Fail)]
    [Arguments(XQueryVersion.V40, CaseOutcome.Pass)]
    public async Task Evaluate_OtherwiseExpression_NeedsTheXQuery40Level(XQueryVersion level, CaseOutcome outcome) =>
        await Assert.That(Run("() otherwise 1", "<assert-eq>1</assert-eq>", level)).IsEqualTo(outcome);

    // The expression of an assertion is compiled under the level of the run, so an assertion may use the 4.0 grammar.
    [Test]
    public async Task Evaluate_XQuery40AssertionExpression_IsCompiledUnderTheLevelOfTheRun() =>
        await Assert
            .That(Run("(1, 2)", "<assert>($result[. gt 5] otherwise 1) = 1</assert>", XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Pass);

    // The XQuery 4.0 run binds the same host services as the 3.x runs (#3453): the XSLT runner behind fn:transform and the default language of a case.
    [Test]
    public async Task Evaluate_FnTransform_IsServedUnderXQuery40()
    {
        const string query =
            "exists(transform(map{'stylesheet-text': '<xsl:stylesheet version=\"3.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\">"
            + "<xsl:template name=\"xsl:initial-template\"><out/></xsl:template></xsl:stylesheet>',"
            + "'initial-template': QName('http://www.w3.org/1999/XSL/Transform', 'initial-template')})?output)";

        await Assert.That(Run(query, "<assert-true/>", XQueryVersion.V40)).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_DefaultLanguageDependency_IsBoundUnderXQuery40()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                "set",
                "<test-case name=\"c1\"><dependency type=\"default-language\" value=\"de\"/>"
                    + "<test>default-language()</test><result><assert-eq>'de'</assert-eq></result></test-case>"
            )
        );

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        await Assert
            .That(Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, XQueryVersion.V40)).Outcome)
            .IsEqualTo(CaseOutcome.Pass);
    }
}
