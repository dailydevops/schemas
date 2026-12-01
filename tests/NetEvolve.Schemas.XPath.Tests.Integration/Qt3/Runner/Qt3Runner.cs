namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Compound;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Evaluated;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Structural;

/// <summary>Runs cases against an engine and checks the assertions of the static, the evaluated, the structural and the compound checker; all others are skipped.</summary>
internal static class Qt3Runner
{
    public static CaseResult Run(Qt3Case testCase, IQt3Engine engine)
    {
        var verdict = Decide(testCase, engine);
        return new CaseResult(testCase.Id, testCase.TestSet, verdict.Outcome, verdict.Reason);
    }

    /// <summary>Decides the assertion of a case; a compound assertion decides each child through this method on a copy of the case.</summary>
    internal static AssertionVerdict Decide(Qt3Case testCase, IQt3Engine engine) =>
        // Cases whose assertion no checker decides are skipped without calling the engine, so they can never pass.
        testCase.Assertion switch
        {
            { IsCompound: true } => CompoundAssertionChecker.Check(testCase, engine),
            { IsEvaluated: true } => EvaluatedAssertionChecker.Check(testCase, engine),
            { IsStructural: true } => StructuralAssertionChecker.Check(testCase, engine),
            _ => StaticAssertionChecker.Check(
                testCase.Assertion,
                testCase.Assertion.IsActive ? engine.Evaluate(testCase) : EngineResult.NotBound
            ),
        };

    public static List<CaseResult> Run(IEnumerable<Qt3Case> cases, IQt3Engine engine)
    {
        var results = new List<CaseResult>();
        foreach (var testCase in cases)
        {
            results.Add(Run(testCase, engine));
        }
        return results;
    }
}
