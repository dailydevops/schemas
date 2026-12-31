namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// The select forms, the failure paths at run time, and the static errors of <c>xsl:iterate</c>, <c>xsl:break</c>,
/// <c>xsl:on-completion</c>, and <c>xsl:next-iteration</c> (issue #20).
/// </summary>
public class IterateErrorTests
{
    private static string Run(FlowHarness harness)
    {
        var status = harness.Execute();
        return status == QueryStatus.Ok
            ? string.Concat(harness.Sink.Events.Select(e => e[(e.IndexOf(':', System.StringComparison.Ordinal) + 1)..]))
            : "problem";
    }

    [Test]
    public async Task Iterate_BreakWithSelect_ReturnsTheValue()
    {
        var harness = new FlowHarness(
            Iterate("(1, 2, 3)", 10, ValueOf(".", null, 11), If(". = 2", 12, Break("'s'", 13)))
        );

        await Assert.That(Run(harness)).IsEqualTo("12s");
    }

    [Test]
    public async Task Iterate_BreakWithFailingSelect_IsAProblem()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, Break("1 idiv 0", 11)));

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Iterate_OnCompletionWithSelect_ReturnsTheValueAfterTheLastItem()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2)",
                10,
                IterParam("t", "0", 11),
                OnCompletion("$t * 10", 12),
                NextIteration(13, WithParam("t", "$t + .", 14))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("30");
    }

    [Test]
    public async Task Iterate_OnCompletionWithFailingSelect_IsAProblem()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, OnCompletion("1 idiv 0", 11), ValueOf(".", null, 12)));

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Iterate_TypedParameter_IsInitializedAndCarried()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2)",
                10,
                IterParamTyped("t", "0", "xs:integer", 11),
                OnCompletion("$t", 12),
                NextIteration(13, WithParam("t", "$t + .", 14))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("3");
    }

    [Test]
    public async Task Iterate_ParameterWithoutSelect_StartsWithTheEmptyString()
    {
        var harness = new FlowHarness(
            Iterate("()", 10, IterParam("t", null, 11), OnCompletion("concat('[', $t, ']')", 12))
        );

        await Assert.That(Run(harness)).IsEqualTo("[]");
    }

    [Test]
    public async Task Iterate_FailingParameterInitializer_IsAProblem()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, IterParam("t", "1 idiv 0", 11), ValueOf("$t", null, 12)));

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Iterate_FailingSelect_IsAProblem()
    {
        var harness = new FlowHarness(Iterate("1 idiv 0", 10, ValueOf(".", null, 11)));

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Iterate_MoreItemsThanTheSequenceLimit_IsTheCodedLimitError()
    {
        var harness = new FlowHarness(Iterate("(1, 2, 3, 4)", 10, ValueOf(".", null, 11)));
        harness.Frame.MaxSequenceLength = 3;

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task NextIteration_ValueBeyondTheSequenceLimit_IsTheCodedLimitError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("t", "0", 11), NextIteration(12, WithParam("t", "(1, 2, 3, 4)", 13)))
        );
        harness.Frame.MaxSequenceLength = 3;

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task NextIteration_FailingValue_IsAProblem()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("t", "0", 11), NextIteration(12, WithParam("t", "1 idiv 0", 13)))
        );

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Compile_BreakWithSelectAndContent_IsAnError()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, Break("'a'", 11, ValueOf("'b'", null, 12))));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3185");
    }

    [Test]
    public async Task Compile_BreakWithInvalidSelect_IsAnError()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, Break("1 +", 11)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_OnCompletionWithSelectAndContent_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, OnCompletion("'a'", 11, ValueOf("'b'", null, 12)), ValueOf(".", null, 13))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3185");
    }

    [Test]
    public async Task Compile_OnCompletionWithInvalidSelect_IsAnError()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, OnCompletion("1 +", 11), ValueOf(".", null, 12)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_OnCompletionAfterTheBody_IsMisplaced()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, ValueOf(".", null, 11), OnCompletion("'a'", 12)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_OnCompletionOutsideAnIterate_IsMisplaced()
    {
        var harness = new FlowHarness(OnCompletion("'a'", 10));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_TwoParametersWithTheSameName_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("n", "0", 11), IterParam("n", "1", 12), ValueOf("$n", null, 13))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE0580");
    }

    [Test]
    public async Task NextIteration_ValueOfAnotherType_IsAProblem()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2)",
                10,
                IterParamTyped("t", "0", "xs:integer", 11),
                ValueOf("$t", null, 12),
                NextIteration(13, WithParam("t", "'a'", 14))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task NextIteration_SequenceForSingleItemParameter_IsAProblem()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2)",
                10,
                IterParamTyped("t", "0", "xs:integer", 11),
                ValueOf("$t", null, 12),
                NextIteration(13, WithParam("t", "(1, 2)", 14))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Compile_ParameterWithAnUnsupportedType_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParamTyped("n", "0", "xs:date", 11), ValueOf("$n", null, 12))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_ParameterWithContent_IsUnsupported()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParamTyped("n", null, null, 11, Text("x", 12)), ValueOf("$n", null, 13))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_ParameterWithInvalidSelect_IsAnError()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, IterParam("n", "1 +", 11), ValueOf("$n", null, 12)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_ParameterWithInvalidName_IsAnError()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, IterParam("1bad", "0", 11), ValueOf("'x'", null, 12)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_IterateWithInvalidSelect_IsAnError()
    {
        var harness = new FlowHarness(Iterate("1 +", 10, ValueOf("'x'", null, 11)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_WithParamSuppliedTwice_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1)",
                10,
                IterParam("n", "0", 11),
                NextIteration(12, WithParam("n", "1", 13), WithParam("n", "2", 14))
            )
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE0670");
    }

    [Test]
    public async Task Compile_WithParamWithContent_IsUnsupported()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1)",
                10,
                IterParam("n", "0", 11),
                NextIteration(12, WithParamContent("n", null, 13, Text("x", 14)))
            )
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_WithParamWithInvalidSelect_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("n", "0", 11), NextIteration(12, WithParam("n", "1 +", 13)))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_WithParamWithInvalidName_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("n", "0", 11), NextIteration(12, WithParam("1bad", "1", 13)))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_NextIterationWithAnInstructionChild_IsMisplaced()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("n", "0", 11), NextIteration(12, ValueOf("'x'", null, 13)))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_NextIterationWithTextChild_IsMisplaced()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, NextIteration(12, "stray")));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task Compile_NextIterationOutsideAnIterate_IsAnError()
    {
        var harness = new FlowHarness(NextIteration(10));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3120");
    }
}
