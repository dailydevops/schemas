namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:assert</c> (XSLT 3.0 section "Assertions", #27): disabled it does nothing and its test is not evaluated; enabled, a false test
/// is a dynamic error with the given error code, or XTMM9001, and the message is built like the one of <c>xsl:message</c>.
/// </summary>
public class AssertTests
{
    private static FlowHarness Enabled(XmlElem element)
    {
        var harness = new FlowHarness(element);
        harness.Run.XsltAssertions = true;
        return harness;
    }

    [Test]
    public async Task Disabled_FalseTest_IsANoOp_AndTheTestIsNotEvaluated()
    {
        var harness = new FlowHarness(XslAssert("false()", "'x'", null, 10));

        var status = harness.Execute();

        await Assert.That(harness.CompileCodes).IsEqualTo(string.Empty);
        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(harness.Run.Focuses.Count).IsEqualTo(0);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Enabled_TrueTest_ProducesNothing()
    {
        var harness = Enabled(XslAssert("true()", null, null, 10));

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(harness.Sink.Events.Count).IsEqualTo(0);
        await Assert.That(harness.Messages.Texts.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Enabled_FalseTest_IsTheCodedErrorXtmm9001_WithTheMessage()
    {
        var harness = Enabled(XslAssert("false()", "'too big'", null, 10));

        var status = harness.Execute();

        var problem = harness.Frame.TakeProblem();
        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
        await Assert.That(problem.Constraint).IsEqualTo("XTMM9001");
        await Assert.That(problem.Message).Contains("too big");
        await Assert.That(problem.Location.Line).IsEqualTo(10);
    }

    [Test]
    public async Task Enabled_FalseTest_MessageFromTheContent()
    {
        var harness = Enabled(XslAssert("false()", null, null, 10, ValueOf("'from content'", null, 11)));

        _ = harness.Execute();

        await Assert.That(harness.Frame.TakeProblem().Message).Contains("from content");
    }

    [Test]
    public async Task Enabled_FalseTest_WithoutAMessage_StillFails()
    {
        var harness = Enabled(XslAssert("false()", null, null, 10));

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XTMM9001");
    }

    [Test]
    public async Task Enabled_CustomErrorCode_IsTheConstraint()
    {
        var harness = Enabled(XslAssert("false()", "'x'", "app:bad", 10));

        _ = harness.Execute();

        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("app:bad");
    }

    [Test]
    public async Task Enabled_ErrorCodeTemplate_IsEvaluated()
    {
        var harness = Enabled(XslAssert("false()", "'x'", "E-{1 + 1}", 10));

        _ = harness.Execute();

        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("E-2");
    }

    [Test]
    public async Task Enabled_FalseTest_StopsTheInstructionsAfterIt()
    {
        var harness = Enabled(ValueOf(null, null, 9, XslAssert("false()", "'x'", null, 10), Seq("'after'", 12)));

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Sink.Joined()).DoesNotContain("after");
    }

    [Test]
    public async Task WithoutTest_IsACompileProblem()
    {
        var harness = new FlowHarness(XslAssert(null, null, null, 10));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).Contains("NES3005");
    }
}
