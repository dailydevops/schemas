namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:iterate</c> (XSLT 3.0 section 8.1, issue #20): iteration parameters, <c>xsl:next-iteration</c>, <c>xsl:break</c>,
/// <c>xsl:on-completion</c>, and the tail position rule.
/// </summary>
public class IterateTests
{
    private static string Run(FlowHarness harness)
    {
        var status = harness.Execute();
        return status == QueryStatus.Ok ? harness.Sink.Joined() : "problem";
    }

    [Test]
    public async Task Iterate_ParameterCarryOver_SumsTheItemsAndCompletes()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2, 3)",
                10,
                IterParam("total", "0", 11),
                OnCompletion(null, 12, ValueOf("$total", null, 13)),
                NextIteration(14, WithParam("total", "$total + .", 15))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("6");
    }

    [Test]
    public async Task Iterate_SetsTheFocus_ItemPositionAndSize()
    {
        var harness = new FlowHarness(
            Iterate("(10, 20)", 10, ValueOf("concat(position(), '/', last(), ':', .)", null, 11))
        );

        await Assert.That(Run(harness)).IsEqualTo("1/2:102/2:20");
    }

    [Test]
    public async Task Iterate_Break_EndsEarlyAndSkipsOnCompletion()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2, 3, 4)",
                10,
                OnCompletion(null, 11, ValueOf("'done'", null, 11)),
                ValueOf(".", null, 12),
                If(". = 3", 13, Break(null, 14, ValueOf("'stop'", null, 14)))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("123stop");
    }

    [Test]
    public async Task Iterate_BreakWithContent_RunsTheContentWithTheFocusOfTheIteration()
    {
        var harness = new FlowHarness(
            Iterate("(5, 6)", 10, Choose(11, When(". = 5", 12, Break(null, 13, ValueOf("concat('b', .)", null, 14)))))
        );

        await Assert.That(Run(harness)).IsEqualTo("b5");
    }

    [Test]
    public async Task Iterate_EmptySelect_OnCompletionSeesTheInitialValues()
    {
        var harness = new FlowHarness(
            Iterate(
                "()",
                10,
                IterParam("n", "42", 11),
                OnCompletion(null, 12, ValueOf("$n", null, 12)),
                NextIteration(13)
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("42");
    }

    [Test]
    public async Task Iterate_NextIteration_BindsTheNewValuesTogether()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2, 3)",
                10,
                IterParam("a", "1", 11),
                IterParam("b", "2", 12),
                OnCompletion(null, 13, ValueOf("concat($a, $b)", null, 13)),
                NextIteration(14, WithParam("a", "$b", 15), WithParam("b", "$a", 16))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("21");
    }

    [Test]
    public async Task Iterate_ParameterNotSupplied_KeepsItsValue()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2, 3)",
                10,
                IterParam("a", "0", 11),
                IterParam("b", "100", 12),
                OnCompletion(null, 13, ValueOf("concat($a, ',', $b)", null, 13)),
                NextIteration(14, WithParam("a", "$a + 1", 15))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("3,100");
    }

    [Test]
    public async Task Iterate_NextIterationUsesALocalVariableOfTheBody()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2, 3)",
                10,
                IterParam("t", "0", 11),
                OnCompletion(null, 12, ValueOf("$t", null, 12)),
                Var("sq", ". * .", 13),
                NextIteration(14, WithParam("t", "$t + $sq", 15))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("14");
    }

    [Test]
    public async Task Iterate_Nested_EachLoopHasItsOwnParametersAndBreak()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1, 2)",
                10,
                IterParam("o", "0", 11),
                OnCompletion(null, 12, ValueOf("concat('o', $o)", null, 12)),
                Iterate(
                    "(7, 8, 9)",
                    13,
                    ValueOf(".", null, 14),
                    If(". = 8", 15, Break(null, 16, ValueOf("'x'", null, 16)))
                ),
                NextIteration(17, WithParam("o", "$o + 1", 18))
            )
        );

        await Assert.That(Run(harness)).IsEqualTo("78x78xo2");
    }

    [Test]
    public async Task Iterate_FailingBody_IsAProblem()
    {
        var harness = new FlowHarness(Iterate("(1)", 10, ValueOf("1 idiv 0", null, 11)));

        await Assert.That(Run(harness)).IsEqualTo("problem");
    }

    [Test]
    public async Task Iterate_RestoresTheOuterFocus()
    {
        var harness = new FlowHarness(Iterate("(1, 2)", 10, Break(null, 11, ValueOf("'x'", null, 11))));
        harness.Frame.Focus = QueryFocus.ForItem(XdmItem.FromInteger(7), 3, 5);

        _ = harness.Execute();

        await Assert.That(harness.Frame.Focus.Position).IsEqualTo(3);
    }

    [Test]
    public async Task Compile_BreakFollowedByAnInstruction_IsNotInTailPosition()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, Break(null, 11, ValueOf("'x'", null, 11)), ValueOf("'y'", null, 12))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3120");
    }

    [Test]
    public async Task Compile_BreakInAForEachOfTheBody_IsNotInTailPosition()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, ForEach("(1, 2)", 11, Break(null, 12, ValueOf("'x'", null, 12))))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3120");
    }

    [Test]
    public async Task Compile_NextIterationInANonTailChoose_IsNotInTailPosition()
    {
        var harness = new FlowHarness(
            Iterate(
                "(1)",
                10,
                IterParam("n", "0", 11),
                Choose(12, When("true()", 13, NextIteration(14, WithParam("n", "1", 15)))),
                ValueOf("'y'", null, 16)
            )
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3120");
    }

    [Test]
    public async Task Compile_BreakOutsideAnIterate_IsAnError()
    {
        var harness = new FlowHarness(Break(null, 10, ValueOf("'x'", null, 10)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3120");
    }

    [Test]
    public async Task Compile_WithParamNamingNoParameter_IsAnError()
    {
        var harness = new FlowHarness(
            Iterate("(1)", 10, IterParam("n", "0", 11), NextIteration(12, WithParam("m", "1", 13)))
        );

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("XTSE3130");
    }

    [Test]
    public async Task Compile_IterateWithoutSelect_IsAnError()
    {
        var harness = new FlowHarness(Iterate(null, 10, ValueOf("'x'", null, 11)));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("NES");
    }
}
