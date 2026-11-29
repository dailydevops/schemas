namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:fork</c> (XSLT 3.0 section 18.2): without streaming the branches run in order and their results are concatenated; the
/// content is <c>xsl:fallback</c> elements and then only <c>xsl:sequence</c> branches or only <c>xsl:for-each-group</c> branches.
/// </summary>
public class ForkTests
{
    private static string Run(XmlElem element)
    {
        var harness = new FlowHarness(element);
        var status = harness.Execute();
        return status == QueryStatus.Ok ? harness.Sink.All() : "problem";
    }

    [Test]
    public async Task Fork_Sequences_ConcatenateInDocumentOrder() =>
        await Assert
            .That(Run(Fork(10, Seq("(1, 2)", 11), Seq("()", 12), Seq("3", 13))))
            .IsEqualTo("item:1|item:2|item:3");

    [Test]
    public async Task Fork_FallbackAndWhitespace_AreIgnored() =>
        await Assert
            .That(Run(Fork(10, X("fallback", 11), "  ", Seq("1", 12), X("fallback", 13), "\n", Seq("2", 14))))
            .IsEqualTo("item:1|item:2");

    [Test]
    public async Task Fork_ForEachGroupBranches_PassTheContentModel()
    {
        // The flow harness registers no grouping folder, so each group branch is only the unsupported construct, not XTSE0010.
        var group = X("for-each-group", 11, A("select", "(1, 2, 1)"), A("group-by", "."), ValueOf("'g'", null, 12));
        var harness = new FlowHarness(Fork(10, group, group));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3204,NES3204");
    }

    [Test]
    public async Task Fork_WithoutBranch_IsACompileError()
    {
        var harness = new FlowHarness(Fork(10, X("fallback", 11)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Fork_OtherElement_IsACompileError()
    {
        var harness = new FlowHarness(Fork(10, Seq("1", 11), ValueOf("'x'", null, 12)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Fork_TextContent_IsACompileError()
    {
        var harness = new FlowHarness(Fork(10, Seq("1", 11), "text"));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Fork_SequenceMixedWithForEachGroup_IsACompileError()
    {
        var group = X("for-each-group", 12, A("select", "(1)"), A("group-by", "."), ValueOf("'g'", null, 13));
        var harness = new FlowHarness(Fork(10, Seq("1", 11), group));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE0010");
    }

    [Test]
    public async Task Fork_FailingBranch_ReturnsTheProblem()
    {
        var harness = new FlowHarness(Fork(10, Seq("1", 11), Seq("1 idiv 0", 12)));

        await Assert.That(harness.Execute()).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }
}
