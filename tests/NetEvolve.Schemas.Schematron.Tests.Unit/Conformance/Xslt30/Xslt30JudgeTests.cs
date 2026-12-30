namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Threading.Tasks;
using System.Xml.Linq;

/// <summary>The assertions of a case: what passes, what fails, and what is never counted as a pass.</summary>
public class Xslt30JudgeTests
{
    private const string Ns = Xslt30Fixture.CatalogNamespace;

    private static XElement Result(string inner) =>
        XElement.Parse($"<result xmlns=\"{Ns}\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">{inner}</result>");

    private static Xslt30Verdict Judge(string assertion, Xslt30Observation observation) =>
        Xslt30Judge.Judge(Result(assertion), observation);

    [Test]
    public async Task AssertXml_Passes_WhenTheCanonicalFormsAreEqual_AndIgnoresAttributeOrder()
    {
        var observation = Xslt30Observation.Result("<out b=\"2\" a=\"1\"><i>6</i></out>");

        await Assert
            .That(Judge("<assert-xml><![CDATA[<out a=\"1\" b=\"2\"><i>6</i></out>]]></assert-xml>", observation).Passed)
            .IsTrue();
        await Assert
            .That(Judge("<assert-xml><![CDATA[<out a=\"1\" b=\"2\"><i>7</i></out>]]></assert-xml>", observation).Passed)
            .IsFalse();
    }

    [Test]
    public async Task Assert_EvaluatesTheXPathOnTheResult_WithTheNamespacesInScope()
    {
        var observation = Xslt30Observation.Result("<out><i>1</i><i>2</i></out>");

        await Assert
            .That(
                Judge(
                    "<assert>count($result/out/i) = 2 and xs:integer($result/out/i[1]) = 1</assert>",
                    observation
                ).Passed
            )
            .IsTrue();
        await Assert.That(Judge("<assert>count($result/out/i) = 3</assert>", observation).Passed).IsFalse();
    }

    [Test]
    public async Task AssertStringValue_ComparesTheStringValueOfTheResult()
    {
        var observation = Xslt30Observation.Result("<out>a<i>b</i></out>");

        await Assert.That(Judge("<assert-string-value>ab</assert-string-value>", observation).Passed).IsTrue();
        await Assert.That(Judge("<assert-string-value>ba</assert-string-value>", observation).Passed).IsFalse();
    }

    [Test]
    public async Task Error_PassesOnlyForTheExpectedCode_AndAStarAcceptsOnlyAnErrorOfTheSpecifications()
    {
        var failure = Xslt30Observation.Failure(
            "FOXT0003",
            "The stylesheet did not compile; NES3301: The body is not streamable (XTSE3430)."
        );

        await Assert.That(Judge("<error code=\"XTSE3430\"/>", failure).Passed).IsTrue();
        await Assert.That(Judge("<error code=\"XTSE0010\"/>", failure).Passed).IsFalse();
        await Assert.That(Judge("<error code=\"*\"/>", failure).Passed).IsTrue();
        await Assert.That(Judge("<error code=\"XTSE3430\"/>", Xslt30Observation.Result("<out/>")).Passed).IsFalse();
    }

    [Test]
    public async Task Error_RecoversTheCodeOfTheRunner_FromBothFormsOfItsMessage()
    {
        var named = Xslt30Observation.Failure(
            "FOXT0003",
            "The transformation failed; XTDE2220: The keys are not in order."
        );
        var parenthesized = Xslt30Observation.Failure(
            "FOXT0003",
            "The transformation failed; NES3301: No template 'main' (XTDE0040)."
        );

        await Assert.That(named.Codes).Contains("XTDE2220");
        await Assert.That(parenthesized.Codes).Contains("XTDE0040");
    }

    [Test]
    [Arguments("NOTRUN", "The case uses packages.")]
    [Arguments("UNEXPECTED", "NullReferenceException: x")]
    [Arguments("CANCELLED", "The run was cancelled.")]
    [Arguments("NORESULT", "The run delivered no principal result.")]
    [Arguments(
        "FOXT0003",
        "The stylesheet did not compile; NES3202: No function matches the name and number of arguments: copy-of#0."
    )]
    [Arguments(
        "FOXT0003",
        "The stylesheet did not compile; NES3204: The attribute 'validation' is not supported (XTSE0010)."
    )]
    public async Task ErrorStar_NeverAcceptsAFailureThatOnlyTheHarnessOrTheLibraryNames(string code, string message)
    {
        var failure = Xslt30Observation.Failure(code, message);

        await Assert.That(failure.IsSpecifiedError).IsFalse();
        await Assert.That(Judge("<error code=\"*\"/>", failure).Passed).IsFalse();
    }

    [Test]
    public async Task AResultNeverSatisfiesAnErrorAssertion_AndAnErrorNeverSatisfiesAResultAssertion()
    {
        var failure = Xslt30Observation.Failure("FOXT0003", "The transformation failed.");

        await Assert.That(Judge("<assert-xml><![CDATA[<out/>]]></assert-xml>", failure).Passed).IsFalse();
        await Assert.That(Judge("<assert>true()</assert>", failure).Passed).IsFalse();
    }

    [Test]
    public async Task AllOf_NeedsEveryChild_AndAnyOf_NeedsOne()
    {
        var observation = Xslt30Observation.Result("<out>6</out>");

        await Assert
            .That(
                Judge(
                    "<all-of><assert>$result/out = 6</assert><assert>$result/out = 7</assert></all-of>",
                    observation
                ).Passed
            )
            .IsFalse();
        await Assert
            .That(
                Judge(
                    "<any-of><assert>$result/out = 6</assert><assert>$result/out = 7</assert></any-of>",
                    observation
                ).Passed
            )
            .IsTrue();
        await Assert
            .That(
                Judge(
                    "<all-of><assert>$result/out = 6</assert><assert-string-value>6</assert-string-value></all-of>",
                    observation
                ).Passed
            )
            .IsTrue();
    }

    [Test]
    [Arguments("<assert-message><assert>true()</assert></assert-message>")]
    [Arguments("<assert-result-document uri=\"x\"><assert>true()</assert></assert-result-document>")]
    [Arguments("<assert-serialization>x</assert-serialization>")]
    public async Task AnAssertionTheJudgeCannotDecide_FailsWithAReason_NeverPasses(string assertion)
    {
        var verdict = Judge(assertion, Xslt30Observation.Result("<out/>"));

        await Assert.That(verdict.Passed).IsFalse();
        await Assert.That(verdict.Reason).Contains("not supported");
    }

    [Test]
    public async Task AnAssertionThatDoesNotCompile_Fails_NeverPasses()
    {
        var verdict = Judge("<assert>1 +</assert>", Xslt30Observation.Result("<out/>"));

        await Assert.That(verdict.Passed).IsFalse();
    }
}
