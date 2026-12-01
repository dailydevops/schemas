namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Compound;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The compound assertions any-of, all-of and not combine the verdicts of their child assertions.</summary>
public class CompoundAssertionTests
{
    private static readonly QName Error = new(QName.ErrorNamespace, "FOER0000");

    private static readonly Qt3Assertion True = new("assert-true");
    private static readonly Qt3Assertion False = new("assert-false");
    private static readonly Qt3Assertion Unsupported = new("serialization-matches", Value: "x");

    private static Qt3Assertion Compound(string kind, params Qt3Assertion[] children) => new(kind, Children: children);

    private static CaseResult Run(Qt3Assertion assertion, EngineResult result) =>
        Qt3Runner.Run(Case(assertion), new FakeEngine(_ => result));

    [Test]
    [Arguments(true, false, CaseOutcome.Pass)]
    [Arguments(false, true, CaseOutcome.Pass)]
    [Arguments(false, false, CaseOutcome.Fail)]
    public async Task AnyOf_PassesWhenOneChildPasses(bool first, bool second, CaseOutcome expected)
    {
        var assertion = Compound("any-of", first ? True : False, second ? True : False);

        // The result is true, so assert-true passes and assert-false fails.
        await Assert.That(Run(assertion, EngineResult.Value(true)).Outcome).IsEqualTo(expected);
    }

    [Test]
    [Arguments(true, true, CaseOutcome.Pass)]
    [Arguments(true, false, CaseOutcome.Fail)]
    [Arguments(false, false, CaseOutcome.Fail)]
    public async Task AllOf_PassesWhenEveryChildPasses(bool first, bool second, CaseOutcome expected)
    {
        var assertion = Compound("all-of", first ? True : False, second ? True : False);

        await Assert.That(Run(assertion, EngineResult.Value(true)).Outcome).IsEqualTo(expected);
    }

    [Test]
    public async Task Not_InvertsTheChild()
    {
        await Assert.That(Run(Compound("not", False), EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Pass);
        await Assert.That(Run(Compound("not", True), EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task Not_OfAnErrorWhereAValueIsExpected_Passes() =>
        await Assert.That(Run(Compound("not", True), EngineResult.Error(Error)).Outcome).IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Compound_WhenTheQueryIsNotBound_FailsInsteadOfInverting()
    {
        await Assert.That(Run(Compound("not", True), EngineResult.NotBound).Outcome).IsEqualTo(CaseOutcome.Fail);
        await Assert.That(Run(Compound("any-of", True), EngineResult.NotBound).Outcome).IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task AnyOf_WithAnUndecidedChild_PassesOnAPassAndOtherwiseIsSkipped()
    {
        await Assert
            .That(Run(Compound("any-of", Unsupported, True), EngineResult.Value(true)).Outcome)
            .IsEqualTo(CaseOutcome.Pass);
        await Assert
            .That(Run(Compound("any-of", Unsupported, False), EngineResult.Value(true)).Outcome)
            .IsEqualTo(CaseOutcome.Skipped);
    }

    [Test]
    public async Task AllOf_WithAnUndecidedChild_FailsOnAFailAndOtherwiseIsSkipped()
    {
        await Assert
            .That(Run(Compound("all-of", Unsupported, False), EngineResult.Value(true)).Outcome)
            .IsEqualTo(CaseOutcome.Fail);
        await Assert
            .That(Run(Compound("all-of", Unsupported, True), EngineResult.Value(true)).Outcome)
            .IsEqualTo(CaseOutcome.Skipped);
    }

    [Test]
    public async Task Not_OfAnUndecidedChild_IsSkipped() =>
        await Assert
            .That(Run(Compound("not", Unsupported), EngineResult.Value(true)).Outcome)
            .IsEqualTo(CaseOutcome.Skipped);

    [Test]
    public async Task Compound_NestedAssertions_AreCombined()
    {
        var assertion = Compound("any-of", Compound("all-of", True, False), Compound("not", False));

        await Assert.That(Run(assertion, EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Compound_WithoutChildren_FollowsTheEmptyCombination()
    {
        await Assert.That(Run(Compound("any-of"), EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Fail);
        await Assert.That(Run(Compound("all-of"), EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Pass);
        await Assert.That(Run(Compound("not"), EngineResult.Value(true)).Outcome).IsEqualTo(CaseOutcome.Skipped);
    }

    [Test]
    public async Task Compound_WithEvaluatedChildren_AsksTheEngineForEachExpression()
    {
        var assertion = Compound(
            "any-of",
            new Qt3Assertion("assert-eq", Value: "1"),
            new Qt3Assertion("assert", Value: "$result = 2")
        );
        var engine = new FakeEngine(c =>
            c.ResultVariable is null
                ? EngineResult.Value(2)
                : EngineResult.Value(c.Query.Contains("eq", StringComparison.Ordinal) ? false : true)
        );

        await Assert.That(Qt3Runner.Run(Case(assertion), engine).Outcome).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Read_CompoundAssertion_KeepsTheChildrenInOrder()
    {
        using var temp = new TempDirectory();
        var root = WriteSuite(
            temp,
            (
                "set",
                TestCase(
                    "c1",
                    result: "<any-of><assert-eq>1</assert-eq><all-of><error code=\"XPST0003\"/><not><assert-true/></not></all-of></any-of>"
                )
            )
        );

        var assertion = Qt3CatalogReader.Read(root)[0].Cases[0].Assertion;

        await Assert.That(assertion.Kind).IsEqualTo("any-of");
        await Assert.That(assertion.IsCompound).IsTrue();
        await Assert.That(assertion.Children!.Count).IsEqualTo(2);
        await Assert.That(assertion.Children![0].Kind).IsEqualTo("assert-eq");
        await Assert.That(assertion.Children![0].Value).IsEqualTo("1");
        var inner = assertion.Children![1];
        await Assert.That(inner.Kind).IsEqualTo("all-of");
        await Assert.That(inner.Children![0].ErrorCode).IsEqualTo("XPST0003");
        await Assert.That(inner.Children![1].Children![0].Kind).IsEqualTo("assert-true");
    }
}
