namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Selections;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Conformance;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

public class Qt3StaticTypingProfileTests
{
    private static readonly string StaticTyping = Dependency("feature", "staticTyping");

    private static Qt3Selection Select(XPathVersion version, string setDependencies, params string[] cases)
    {
        using var temp = new TempDirectory();
        var root = WriteSuite(temp, ("set", setDependencies + string.Concat(cases)));
        return Qt3StaticTypingProfile.Select(Qt3CatalogReader.Read(root), version);
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Select_CaseWithTheDependency_IsSelectedAndOtherCasesAreNot(XPathVersion version)
    {
        var selection = Select(version, "", TestCase("typed", StaticTyping), TestCase("plain"));

        await Assert.That(selection.Selected.Select(static c => c.Id)).IsEquivalentTo(["set/typed"]);
        await Assert.That(selection.Excluded).IsEmpty();
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Select_SetWithTheDependency_SelectsEveryCaseOfTheSet(XPathVersion version)
    {
        var selection = Select(version, StaticTyping, TestCase("a"), TestCase("b"));

        await Assert.That(selection.Selected.Count).IsEqualTo(2);
    }

    [Test]
    [Arguments(XPathVersion.V20, "namespace-axis")]
    [Arguments(XPathVersion.V30, "namespace-axis")]
    [Arguments(XPathVersion.V31, "namespace-axis")]
    public async Task Select_CaseWithAnotherUnmetDependency_IsExcludedWithThatReasonOnly(
        XPathVersion version,
        string feature
    )
    {
        var selection = Select(version, "", TestCase("c1", StaticTyping + Dependency("feature", feature)));

        await Assert.That(selection.Selected).IsEmpty();
        await Assert.That(selection.Excluded[0].Reason).Contains(feature);
        await Assert.That(selection.Excluded[0].Reason).DoesNotContain("staticTyping");
    }

    [Test]
    [Arguments(XPathVersion.V20)]
    [Arguments(XPathVersion.V30)]
    [Arguments(XPathVersion.V31)]
    public async Task Select_DependencyThatIsNotSatisfied_DoesNotCarryTheFeature(XPathVersion version)
    {
        var selection = Select(version, "", TestCase("c1", Dependency("feature", "staticTyping", "false")));

        await Assert.That(selection.Selected).IsEmpty();
    }

    [Test]
    public async Task Select_UnknownVersion_Throws() =>
        await Assert.That(() => Select((XPathVersion)99, "")).Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task BaselineDirectoryOf_UnknownVersion_Throws() =>
        await Assert
            .That(() => Qt3StaticTypingProfile.BaselineDirectoryOf((XPathVersion)99))
            .Throws<ArgumentOutOfRangeException>();

    [Test]
    public async Task DefaultSelection_StillExcludesTheDependency_AndTheProfileMeetsItOnly()
    {
        using var temp = new TempDirectory();
        var root = WriteSuite(temp, ("set", TestCase("typed", StaticTyping)));
        var sets = Qt3CatalogReader.Read(root);

        await Assert.That(Qt3Selector.Select(sets).Selected).IsEmpty();
        await Assert.That(Qt3Xp3Selector.Select(sets, Qt3SpecLevel.XPath31).Selected).IsEmpty();
        await Assert.That(Qt3Selector.Select(sets, staticTyping: true).Selected.Count).IsEqualTo(1);
        await Assert
            .That(Qt3Xp3Selector.Select(sets, Qt3SpecLevel.XPath31, staticTyping: true).Selected.Count)
            .IsEqualTo(1);
    }

    [Test]
    public async Task Evaluate_StaticTypingOn_RaisesTheStaticTypeErrorOfADeadBranch()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                "set",
                "<test-case name=\"c1\"><test>if (false()) then 1 + 'a' else 2</test><result><assert-eq>2</assert-eq></result></test-case>"
            )
        );
        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        var off = new Qt3Engine(root).Evaluate(testCase);
        var on = new Qt3Engine(root, XPathVersion.V20, staticTyping: true).Evaluate(testCase);

        await Assert.That(off.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(on.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(on.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "XPTY0004"));
    }

    [Test]
    public async Task Evaluate_CaseMarkedForStaticTyping_RaisesTheStaticTypeErrorWithoutTheEngineOption()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                "set",
                "<test-case name=\"c1\"><test>if (false()) then 1 + 'a' else 2</test><result><assert-eq>2</assert-eq></result></test-case>"
            )
        );
        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        var unmarked = new Qt3Engine(root).Evaluate(testCase);
        var marked = new Qt3Engine(root).Evaluate(testCase with { StaticTyping = true });

        await Assert.That(unmarked.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(marked.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(marked.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "XPTY0004"));
    }

    [Test]
    public async Task Evaluate_CaseMarkedForStaticTyping_DoesNotTypeTheExpressionOfAnAssertion()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            ("set", "<test-case name=\"c1\"><test>1 + 1</test><result><assert-eq>2</assert-eq></result></test-case>")
        );
        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0] with { StaticTyping = true };

        var result = Qt3Runner.Run(testCase, new Qt3Engine(root));

        await Assert.That(result.Outcome).IsEqualTo(NetEvolve.Schemas.Conformance.Results.CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_StaticTypingOn_DoesNotTypeTheExpressionOfAnAssertion()
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            ("set", "<test-case name=\"c1\"><test>1 + 1</test><result><assert-eq>2</assert-eq></result></test-case>")
        );
        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];

        var result = Qt3Runner.Run(testCase, new Qt3Engine(root, XPathVersion.V20, staticTyping: true));

        await Assert.That(result.Outcome).IsEqualTo(NetEvolve.Schemas.Conformance.Results.CaseOutcome.Pass);
    }

    [Test]
    public async Task Regressions_CasePassingOffAndFailingOn_IsReportedWithItsReason()
    {
        var typed = Case(new Qt3Assertion("assert-true"));
        var broken = Case(new Qt3Assertion("assert-true")) with { Name = "c2" };
        var off = new FakeEngine(_ => EngineResult.Value(true));
        var on = new FakeEngine(c => c.Name == "c2" ? EngineResult.Value(false) : EngineResult.Value(true));

        var regressions = Qt3StaticTypingConformanceTests.Regressions([typed, broken], off, on);

        await Assert.That(regressions.Count).IsEqualTo(1);
        await Assert.That(regressions[0]).StartsWith(broken.Id);
    }

    [Test]
    public async Task Regressions_CaseFailingOff_IsNotARegressionWhateverOnDoes()
    {
        var testCase = Case(new Qt3Assertion("assert-true"));
        var off = new FakeEngine(_ => EngineResult.Value(false));
        var on = new FakeEngine(_ => EngineResult.Value(false));

        await Assert.That(Qt3StaticTypingConformanceTests.Regressions([testCase], off, on)).IsEmpty();
        await Assert.That(on.Calls).IsEqualTo(0);
    }
}
