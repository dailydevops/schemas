namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;
using static PatternFixture;

/// <summary>
/// A parenthesized pattern of single steps inside a path pattern (#1494, XSLT 3.0 section 5.5): the node matches the parenthesized
/// pattern or the steps after it, and the parent, or after <c>//</c> one of the ancestors, matches the steps before it.
/// </summary>
public class PatternParenthesizedStepTests
{
    private static string Keys(string pattern) => MatchingKeys(pattern, new PatternTestBinding(true));

    [Test]
    [Arguments("root/(a)", "a1 a2")]
    [Arguments("root/(a|p:e)", "a1 a2 e")]
    [Arguments("root/(b)", "")]
    [Arguments("other/(a)", "")]
    [Arguments("root/(a)[@n = '2']", "a2")]
    [Arguments("root/(a[@n = '1'] | p:e)", "a1 e")]
    [Arguments("(root)/(a)", "a1 a2")]
    [Arguments("/root/(a)", "a1 a2")]
    [Arguments("root//(b)", "b1 b2 a2b")]
    [Arguments("other//(b)", "")]
    [Arguments("a/(b)", "b1 b2 a2b")]
    public async Task Matches_ParenthesizedLastStep_MatchesTheNodeAndItsParent(string pattern, string expected) =>
        await Assert.That(Keys(pattern)).IsEqualTo(expected);

    [Test]
    [Arguments("root/(a|p:e)/b", "b1 b2 a2b")]
    [Arguments("root/(p:e)/b", "")]
    [Arguments("root/(a)/b[@k]", "b2")]
    [Arguments("(root)/(a)/b", "b1 b2 a2b")]
    [Arguments("(root)/(a)[@n = '2']/b", "a2b")]
    [Arguments("(root)/(a)[@n = '3']/b", "")]
    [Arguments("/root/(a)/b", "b1 b2 a2b")]
    [Arguments("/other/(a)/b", "")]
    [Arguments("root//(a)/b", "b1 b2 a2b")]
    [Arguments("root/(a)//b", "b1 b2 a2b")]
    [Arguments("root/(a)/(b)", "b1 b2 a2b")]
    [Arguments("other/(a)/b", "")]
    [Arguments("(a | p:e)[@n]/(b)", "b1 b2 a2b")]
    [Arguments("root/(a)/b | p:e", "b1 b2 a2b e")]
    public async Task Matches_ParenthesizedMiddleStep_MatchesTheParentChain(string pattern, string expected) =>
        await Assert.That(Keys(pattern)).IsEqualTo(expected);

    [Test]
    [Arguments("root/(a/b)")]
    [Arguments("root/(a|b/c)/b")]
    public async Task TryCompile_ParenthesizedStepOfSeveralSteps_ReportsUnsupportedPattern(string pattern)
    {
        var matcher = new PatternMatcher(new PatternTestBinding(true));

        var compiled = matcher.TryCompile(pattern, PatternUse.RuleContext, Scope, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.PatternUnsupported);
    }

    [Test]
    [Arguments("//(a)")]
    [Arguments("root/(a/b)/(c)")]
    [Arguments("root/(a/b)/(c)/d")]
    [Arguments("root/(a)/parent::b")]
    [Arguments("root/(a)/b/following::c")]
    public async Task TryCompile_ParenthesizedStepWithAnUnsupportedNeighbor_ReportsUnsupportedPattern(string pattern)
    {
        var matcher = new PatternMatcher(new PatternTestBinding(true));

        var compiled = matcher.TryCompile(pattern, PatternUse.RuleContext, Scope, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.PatternUnsupported);
    }

    [Test]
    public async Task TryCompile_ParenthesizedMiddleStepUnderXPathBinding_ReportsUnsupportedPattern()
    {
        var matcher = new PatternMatcher(new PatternTestBinding());

        var compiled = matcher.TryCompile("root/(a|b)/c", PatternUse.RuleContext, Scope, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.PatternUnsupported);
    }

    // The shape of the UBL French CTC rules under the real xslt2 binding.
    [Test]
    public async Task Validate_ParenthesizedMiddleStepUnderXslt2_FiresOnTheReferenceOfALineOnly()
    {
        var schema = PipelineFixture.Wrap(
            """
            <ns prefix="i" uri="urn:i"/>
            <ns prefix="c" uri="urn:c"/>
            <pattern id="refs">
              <rule context="(i:Invoice | i:CreditNote)[c:Id]/(c:Line | c:CreditLine)/c:Ref">
                <assert test="false()">Ref.</assert>
              </rule>
            </pattern>
            """,
            " queryBinding=\"xslt2\""
        );
        var validator = PipelineFixture.Build(schema);

        var invoice = PipelineFixture.Validate(
            validator,
            "<Invoice xmlns=\"urn:i\" xmlns:c=\"urn:c\"><c:Id/><c:Line><c:Ref/></c:Line><c:Other><c:Ref/></c:Other></Invoice>"
        );
        var credit = PipelineFixture.Validate(
            validator,
            "<CreditNote xmlns=\"urn:i\" xmlns:c=\"urn:c\"><c:Id/><c:CreditLine><c:Ref/></c:CreditLine></CreditNote>"
        );
        var withoutId = PipelineFixture.Validate(
            validator,
            "<Invoice xmlns=\"urn:i\" xmlns:c=\"urn:c\"><c:Line><c:Ref/></c:Line></Invoice>"
        );

        await Assert.That(invoice.Issues.Count).IsEqualTo(1);
        await Assert.That(credit.Issues.Count).IsEqualTo(1);
        await Assert.That(withoutId.IsValid).IsTrue();
    }
}
