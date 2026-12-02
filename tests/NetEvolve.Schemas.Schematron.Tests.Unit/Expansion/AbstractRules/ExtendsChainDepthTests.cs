namespace NetEvolve.Schemas.Schematron.Tests.Unit.Expansion.AbstractRules;

using System;
using System.Globalization;
using System.Threading;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Schematron.Expansion.AbstractRules;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

/// <summary>A very long extends chain ends with a coded diagnostic instead of a stack overflow (#1914).</summary>
public class ExtendsChainDepthTests
{
    private const int SmallStack = 256 * 1024;

    private static DocumentLocation At(int line) => new("rules.sch", line, 1);

    private static SchematronRule[] Chain(int length)
    {
        var rules = new SchematronRule[length + 1];
        for (var i = 1; i <= length; i++)
        {
            var next = (i + 1).ToString(CultureInfo.InvariantCulture);
            SchematronNode item =
                i < length
                    ? new SchematronExtends(At(i), "r" + next, null)
                    : new SchematronAssert(At(i), "true()", "a", [], null, null, null, [], [], FakeModel.Message("a"));
            rules[i - 1] = new SchematronRule(
                At(i),
                "r" + i.ToString(CultureInfo.InvariantCulture),
                null,
                null,
                [],
                null,
                null,
                true,
                null,
                [],
                [item],
                null
            );
        }

        rules[length] = new SchematronRule(
            At(length + 1),
            null,
            "/",
            null,
            [],
            null,
            null,
            false,
            null,
            [],
            [new SchematronExtends(At(length + 1), "r1", null)],
            null
        );
        return rules;
    }

    private static (bool Ok, FakeProblemSink Problems) Expand(int length)
    {
        var rules = Chain(length);
        var problems = new FakeProblemSink();
        var ok = false;
        var thread = new Thread(
            () =>
            {
                SchematronPatternBase pattern = new SchematronPattern(
                    At(1),
                    null,
                    false,
                    null,
                    null,
                    null,
                    null,
                    [],
                    [],
                    [],
                    rules,
                    null
                );
                ok = AbstractRuleExpander.TryExpand([], [pattern], problems, out _);
            },
            SmallStack
        );
        thread.Start();
        thread.Join();
        return (ok, problems);
    }

    [Test]
    public async Task Extends_ChainBeyondTheDepthLimit_ReportsAbstractInvalidOnce()
    {
        var (ok, problems) = Expand(5_000);

        await Assert.That(ok).IsFalse();
        await Assert.That(problems.Problems.Count).IsEqualTo(1);
        await Assert.That(problems.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.AbstractTargetInvalid);
    }

    [Test]
    public async Task Extends_ChainWithinTheDepthLimit_Expands()
    {
        var (ok, problems) = Expand(100);

        await Assert.That(ok).IsTrue();
        await Assert.That(problems.Problems.Count).IsEqualTo(0);
    }
}
