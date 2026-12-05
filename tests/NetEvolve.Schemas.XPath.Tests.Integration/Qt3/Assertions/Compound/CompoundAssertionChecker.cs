namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Compound;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;

/// <summary>
/// Checks any-of, all-of and not by combining the verdicts of the child assertions, each decided by the runner on a copy of the case.
/// </summary>
/// <remarks>
/// A child that no checker decides is skipped, and a skipped child makes the combination skipped unless the other children already
/// settle it: a pass for any-of, a fail for all-of. A query that is not bound fails the case, because inverting it for not
/// would turn a missing engine into a pass.
/// </remarks>
internal static class CompoundAssertionChecker
{
    public static AssertionVerdict Check(Qt3Case testCase, IQt3Engine engine)
    {
        var assertion = testCase.Assertion;
        var children = assertion.Children ?? [];
        var probe = engine.Evaluate(testCase);
        if (probe.Kind == EngineResultKind.NotBound && !probe.IsLimitBreach)
        {
            return new(CaseOutcome.Fail, probe.Reason);
        }

        var verdicts = new List<AssertionVerdict>(children.Count);
        foreach (var child in children)
        {
            verdicts.Add(Qt3Runner.Decide(testCase with { Assertion = child }, engine));
        }

        return assertion.Kind switch
        {
            "any-of" => AnyOf(verdicts),
            "all-of" => AllOf(verdicts),
            _ => Not(verdicts),
        };
    }

    private static AssertionVerdict AnyOf(List<AssertionVerdict> verdicts)
    {
        var skipped = false;
        foreach (var verdict in verdicts)
        {
            if (verdict.Outcome == CaseOutcome.Pass)
            {
                return new(CaseOutcome.Pass);
            }
            skipped |= verdict.Outcome == CaseOutcome.Skipped;
        }

        return skipped
            ? new(CaseOutcome.Skipped, "any-of: a child assertion is not checked by the runner")
            : new(CaseOutcome.Fail, "any-of: no child assertion held");
    }

    private static AssertionVerdict AllOf(List<AssertionVerdict> verdicts)
    {
        var skipped = false;
        foreach (var verdict in verdicts)
        {
            if (verdict.Outcome == CaseOutcome.Fail)
            {
                return new(CaseOutcome.Fail, $"all-of: {verdict.Reason}");
            }
            skipped |= verdict.Outcome == CaseOutcome.Skipped;
        }

        return skipped
            ? new(CaseOutcome.Skipped, "all-of: a child assertion is not checked by the runner")
            : new(CaseOutcome.Pass);
    }

    private static AssertionVerdict Not(List<AssertionVerdict> verdicts) =>
        verdicts is [{ Outcome: CaseOutcome.Pass }] ? new(CaseOutcome.Fail, "not: the child assertion held")
        : verdicts is [{ Outcome: CaseOutcome.Fail }] ? new(CaseOutcome.Pass)
        : new(CaseOutcome.Skipped, "not: the child assertion is not checked by the runner");
}
