namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:try</c> and <c>xsl:catch</c> (XSLT 3.0 section 8.3): the output of the try body is held back and dropped when a dynamic error
/// is caught, the first matching <c>xsl:catch</c> runs, and a limit violation is never caught.
/// </summary>
public class TryTests
{
    private const string ErrNamespace = "http://www.w3.org/2005/xqt-errors";

    private static string Run(XmlElem element)
    {
        var harness = new FlowHarness(element);
        var status = harness.Execute();
        return status == QueryStatus.Ok ? harness.Sink.All() : $"problem:{harness.Frame.TakeProblem().Constraint}";
    }

    [Test]
    public async Task Try_WithoutError_PassesTheOutputAndSkipsTheCatch() =>
        await Assert
            .That(Run(Try(10, Seq("1", 11), Seq("2", 12), Catch(13, Seq("'c'", 14)))))
            .IsEqualTo("item:1|item:2");

    [Test]
    public async Task Try_WithAnError_DropsThePartialOutputAndRunsTheCatch() =>
        await Assert
            .That(Run(Try(10, Seq("1", 11), Seq("1 idiv 0", 12), Seq("3", 13), Catch(14, Seq("'c'", 15)))))
            .IsEqualTo("item:c");

    [Test]
    public async Task Try_RollbackOutputNo_KeepsThePartialOutput() =>
        await Assert
            .That(
                Run(Try(10, A("rollback-output", "no"), Seq("1", 11), Seq("1 idiv 0", 12), Catch(14, Seq("'c'", 15))))
            )
            .IsEqualTo("item:1|item:c");

    [Test]
    public async Task Try_SelectAttribute_IsTheTryBody() =>
        await Assert.That(Run(Try(10, A("select", "1 idiv 0"), Catch(11, Seq("'c'", 12))))).IsEqualTo("item:c");

    [Test]
    public async Task Try_TheFirstMatchingCatchRuns() =>
        await Assert
            .That(
                Run(
                    Try(
                        10,
                        Seq("1 idiv 0", 11),
                        Catch(12, A("errors", "Q{urn:other}*"), Seq("'a'", 13)),
                        Catch(14, A("errors", "Q{" + ErrNamespace + "}FOAR0001 Q{urn:x}y"), Seq("'b'", 15)),
                        Catch(16, Seq("'c'", 17))
                    )
                )
            )
            .IsEqualTo("item:b");

    [Test]
    [Arguments("*")]
    [Arguments("*:FOAR0001")]
    [Arguments("Q{http://www.w3.org/2005/xqt-errors}*")]
    public async Task Try_CatchErrors_NameTestsMatch(string errors) =>
        await Assert
            .That(Run(Try(10, Seq("1 idiv 0", 11), Catch(12, A("errors", errors), Seq("'c'", 13)))))
            .IsEqualTo("item:c");

    [Test]
    public async Task Try_NoMatchingCatch_PropagatesTheError() =>
        await Assert
            .That(Run(Try(10, Seq("1 idiv 0", 11), Catch(12, A("errors", "Q{urn:other}FOAR0001"), Seq("'c'", 13)))))
            .IsEqualTo("problem:FOAR0001");

    [Test]
    public async Task Try_Nested_AnErrorInTheInnerCatchReachesTheOuterCatch() =>
        await Assert
            .That(
                Run(
                    Try(10, Try(11, Seq("1 idiv 0", 12), Catch(13, Seq("2 idiv 0", 14))), Catch(15, Seq("'outer'", 16)))
                )
            )
            .IsEqualTo("item:outer");

    [Test]
    public async Task Try_Nested_InnerCatchHandlesWithoutTheOuter() =>
        await Assert
            .That(
                Run(
                    Try(
                        10,
                        Seq("'a'", 11),
                        Try(12, Seq("1 idiv 0", 13), Catch(14, Seq("'inner'", 15))),
                        Catch(16, Seq("'outer'", 17))
                    )
                )
            )
            .IsEqualTo("item:a|item:inner");

    [Test]
    public async Task Try_LimitViolation_IsNotCaught()
    {
        var harness = new FlowHarness(
            Try(10, ForEach("(1, 2, 3)", 11, ValueOf("'x'", null, 12)), Catch(13, Seq("'c'", 14)))
        );
        harness.Frame.MaxSequenceLength = 2;

        await Assert.That(harness.Execute()).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Try_Cancellation_IsNotCaught()
    {
        using var source = new System.Threading.CancellationTokenSource();
        var harness = new FlowHarness(
            Try(10, ForEach("(1, 2)", 11, ValueOf("'x'", null, 12)), Catch(13, Seq("'c'", 14))),
            source.Token
        );
        await source.CancelAsync();

        await Assert.That(() => harness.Execute()).Throws<OperationCanceledException>();
    }

    [Test]
    public async Task Try_WithoutCatch_IsACompileError()
    {
        var harness = new FlowHarness(Try(10, Seq("1", 11)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Try_InstructionAfterCatch_IsACompileError()
    {
        var harness = new FlowHarness(Try(10, Seq("1", 11), Catch(12, Seq("2", 13)), Seq("3", 14)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Try_SelectAndContent_IsACompileError()
    {
        var harness = new FlowHarness(Try(10, A("select", "1"), Seq("1", 11), Catch(12, Seq("2", 13))));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE3140");
    }

    [Test]
    public async Task Catch_SelectAndContent_IsACompileError()
    {
        var harness = new FlowHarness(Try(10, Seq("1", 11), Catch(12, A("select", "1"), Seq("2", 13))));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE3150");
    }

    [Test]
    public async Task Try_InvalidRollbackOutput_IsACompileError()
    {
        var harness = new FlowHarness(Try(10, A("rollback-output", "maybe"), Seq("1", 11), Catch(12, Seq("2", 13))));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3006/XTSE0020");
    }

    [Test]
    [Arguments(" ")]
    [Arguments("p:x")]
    [Arguments("Q{urn:x}")]
    [Arguments("a:b:c")]
    [Arguments("Q{urn:x")]
    public async Task Catch_InvalidErrorsAttribute_IsACompileError(string errors)
    {
        var harness = new FlowHarness(Try(10, Seq("1", 11), Catch(12, A("errors", errors), Seq("2", 13))));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).StartsWith("NES3006/");
    }

    [Test]
    public async Task Catch_ErrorsAttributeWithWildcardPrefixAndNoPrefix_Matches() =>
        await Assert
            .That(Run(Try(10, Seq("1 idiv 0", 11), Catch(12, A("errors", "*:FOAR0001"), Seq("'c'", 13)))))
            .IsEqualTo("item:c");

    [Test]
    public async Task Catch_ErrorsAttributeWithoutNamespace_DoesNotMatchAnErrError() =>
        await Assert
            .That(Run(Try(10, Seq("1 idiv 0", 11), Catch(12, A("errors", "FOAR0001"), Seq("'c'", 13)))))
            .IsEqualTo("problem:FOAR0001");

    [Test]
    public async Task Catch_OutsideATry_IsMisplaced()
    {
        var harness = new FlowHarness(Catch(10, Seq("1", 11)));

        await Assert.That(harness.Executable).IsNull();
    }
}
