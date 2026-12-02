namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Templates;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>The run-time seams of <c>xsl:next-match</c> and <c>xsl:apply-imports</c> (#18, #17): a run without templates and a call without a current rule.</summary>
public class NextMatchExecutableTests
{
    private static readonly DocumentLocation Location = new(null, 2, 3);

    [Test]
    [Arguments(false, "apply imports")]
    [Arguments(true, "apply the next match")]
    public async Task Execute_OnARunWithoutTemplates_IsTheUnsupportedConstructError(bool nextMatch, string text)
    {
        var executable = new XsltApplyImportsExecutable([], 0, nextMatch, Location);
        using var query = new FakeQueryRun();
        var frame = new XsltFrame(query);

        var status = executable.TryExecute(frame, new FakeSequenceSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        var problem = frame.TakeProblem();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(problem.Message).Contains(text);
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Execute_WithoutACurrentRule_IsXTDE0560(bool nextMatch)
    {
        using var run = new MiniRun();
        var caller = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder());
        run.FunctionCalls = new XsltFunctionHost(
            new XsltFunctionTableBuilder().Build(),
            new XsltFunctionCaller(run, new RecordingSlotBinder(), new SpanInterningNameTable(100), default),
            run
        )
        {
            Templates = caller,
        };
        var executable = new XsltApplyImportsExecutable([], 0, nextMatch, Location);
        var frame = new XsltFrame(run);

        var status = executable.TryExecute(frame, new FakeSequenceSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Constraint).IsEqualTo("XTDE0560");
    }

    [Test]
    public async Task TryNextMatch_WithNullArguments_Throws()
    {
        using var run = new MiniRun();
        var caller = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder());
        var frame = new XsltFrame(run);
        var sink = new FakeSequenceSink();

        await Assert.That(() => caller.TryNextMatch(null!, sink, [], Location)).Throws<ArgumentNullException>();
        await Assert.That(() => caller.TryNextMatch(frame, null!, [], Location)).Throws<ArgumentNullException>();
        await Assert.That(() => caller.TryNextMatch(frame, sink, null!, Location)).Throws<ArgumentNullException>();
    }
}
