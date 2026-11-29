namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:perform-sort</c> (XSLT 3.0 section 13.2): the sequence comes from <see langword="select"/> or from a sequence constructor,
/// the keys are those of <c>xsl:sort</c>, the order is stable, and the sorted items are the result.
/// </summary>
public class PerformSortTests
{
    private static string Sorted(XmlElem element, params string[] variables)
    {
        var harness = new FlowHarness(element, variables);
        var status = harness.Execute();
        return status == QueryStatus.Ok ? harness.Sink.All() : "problem";
    }

    [Test]
    public async Task PerformSort_Select_SortsAscendingByDefault() =>
        await Assert.That(Sorted(PerformSort("(3, 1, 2)", 10, Sort(null, null, 11)))).IsEqualTo("item:1|item:2|item:3");

    [Test]
    public async Task PerformSort_Descending_ReversesTheOrder() =>
        await Assert
            .That(Sorted(PerformSort("(3, 1, 2)", 10, Sort(".", "descending", 11))))
            .IsEqualTo("item:3|item:2|item:1");

    [Test]
    public async Task PerformSort_MultipleKeys_TheSecondBreaksTies()
    {
        var element = PerformSort("(21, 11, 12, 22)", 10, Sort(". mod 10", null, 11), Sort(".", "descending", 12));

        await Assert.That(Sorted(element)).IsEqualTo("item:21|item:11|item:22|item:12");
    }

    [Test]
    public async Task PerformSort_EqualKeys_KeepTheInputOrder()
    {
        var element = PerformSort("(11, 21, 12, 22, 13)", 10, Sort(". mod 10", null, 11));

        await Assert.That(Sorted(element)).IsEqualTo("item:11|item:21|item:12|item:22|item:13");
    }

    [Test]
    public async Task PerformSort_DataTypeText_ComparesAsStrings()
    {
        var element = PerformSort("(10, 9, 100)", 10, Sort(".", null, 11, dataType: "text"));

        await Assert.That(Sorted(element)).IsEqualTo("item:10|item:100|item:9");
    }

    [Test]
    public async Task PerformSort_SequenceConstructor_IsSorted()
    {
        var harness = new FlowHarness(PerformSort(null, 10, Sort(".", "descending", 11), Seq("(1, 3, 2)", 12)));
        var sink = new ItemSequenceSink(SinkTestSupport.NewTable());

        var status = harness.Execute(sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        var result = sink.Result;
        await Assert.That(result.Count).IsEqualTo(3);
        await Assert.That(result[0].TryGetInteger(out var first) ? first : -1).IsEqualTo(3L);
        await Assert.That(result[2].TryGetInteger(out var last) ? last : -1).IsEqualTo(1L);
    }

    [Test]
    public async Task PerformSort_EmptyInput_ProducesNothing() =>
        await Assert.That(Sorted(PerformSort("()", 10, Sort(".", null, 11)))).IsEqualTo(string.Empty);

    [Test]
    public async Task PerformSort_WithoutSortKey_IsACompileError()
    {
        var harness = new FlowHarness(PerformSort("(1, 2)", 10));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task PerformSort_SelectWithContent_IsACompileError()
    {
        var harness = new FlowHarness(PerformSort("(1, 2)", 10, Sort(".", null, 11), Seq("3", 12)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE1040");
    }

    [Test]
    public async Task PerformSort_ReportsTheSlotsOfSelectBodyAndKeys()
    {
        var harness = new FlowHarness(PerformSort("$a", 10, Sort("$b", null, 11)), "a", "b", "c");

        await Assert.That(((IXsltSlotReader)harness.Executable!).ReferencedSlots.ToArray()).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task PerformSort_BodySlots_AreReported()
    {
        var harness = new FlowHarness(PerformSort(null, 10, Sort(".", null, 11), Seq("$c", 12)), "a", "b", "c");

        await Assert.That(((IXsltSlotReader)harness.Executable!).ReferencedSlots.ToArray()).IsEquivalentTo([2]);
    }

    [Test]
    public async Task PerformSort_FailingSelect_ReturnsTheProblem()
    {
        var harness = new FlowHarness(PerformSort("1 idiv 0", 10, Sort(".", null, 11)));

        await Assert.That(harness.Execute()).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task PerformSort_FailingBody_ReturnsTheProblem()
    {
        var harness = new FlowHarness(PerformSort(null, 10, Sort(".", null, 11), Seq("1 idiv 0", 12)));

        await Assert
            .That(harness.Execute(new ItemSequenceSink(SinkTestSupport.NewTable())))
            .IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task PerformSort_FailingKey_ReturnsTheProblem()
    {
        var harness = new FlowHarness(PerformSort("(1, 2)", 10, Sort("1 idiv 0", null, 11)));

        await Assert.That(harness.Execute()).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task PerformSort_MoreItemsThanTheSequenceLimit_IsTheCodedLimitError()
    {
        var harness = new FlowHarness(PerformSort("(1, 2, 3, 4)", 10, Sort(".", null, 11)));
        harness.Frame.MaxSequenceLength = 3;

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task PerformSort_SequenceConstructor_OverATextSink_IsTheUnsupportedConstructError()
    {
        var harness = new FlowHarness(PerformSort(null, 10, Sort(".", null, 11), Seq("(1, 2)", 12)));
        using var text = new TextSink(100);

        var status = harness.Execute(text);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task PerformSort_SelectWithFallbackAndWhitespace_Compiles()
    {
        var element = PerformSort("(2, 1)", 10, Sort(".", null, 11), "  ", X("fallback", 12), "\n");

        await Assert.That(Sorted(element)).IsEqualTo("item:1|item:2");
    }

    [Test]
    public async Task PerformSort_SelectWithAComment_Compiles()
    {
        var element = PerformSort("(2, 1)", 10, Sort(".", null, 11), new XmlComment("note"));

        await Assert.That(Sorted(element)).IsEqualTo("item:1|item:2");
    }
}
