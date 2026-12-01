namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Templates;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Assertions;
using NetEvolve.Schemas.Schematron.Tests.Unit.Evaluation.Patterns;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;

/// <summary>The table of named templates (XSLT 2.0 section 10.1, #15): the duplicate rule XTSE0660, import precedence, and the slots.</summary>
public class TemplateTableTests
{
    private static XsltTemplateComponent Component(string name, int line, int slotBase = 3, int slotCount = 2) =>
        new(
            new XPathQName(string.Empty, name),
            name,
            [],
            new XsltBodyExecutable([]),
            slotBase,
            slotCount,
            [],
            new DocumentLocation(null, line, 1)
        );

    [Test]
    public async Task TryAdd_OfTwoTemplatesAtOnePrecedence_IsXTSE0660WithTheLineOfTheOther()
    {
        var builder = new XsltTemplateTableBuilder();

        var first = builder.TryAdd(Component("t", 4), 1, out _);
        var second = builder.TryAdd(Component("t", 9), 1, out var problem);

        await Assert.That(first).IsTrue();
        await Assert.That(second).IsFalse();
        await Assert.That(problem.Constraint).IsEqualTo("XTSE0660");
        await Assert.That(problem.Message).Contains("line 4");
        await Assert.That(problem.Location.Line).IsEqualTo(9);
    }

    [Test]
    public async Task TryAdd_OfAHigherPrecedence_ReplacesTheTemplate()
    {
        var builder = new XsltTemplateTableBuilder();
        _ = builder.TryAdd(Component("t", 4), 1, out _);

        var added = builder.TryAdd(Component("t", 9), 2, out _);
        var found = builder.Build().TryGet(new XPathQName(string.Empty, "t"), out var winner);

        await Assert.That(added).IsTrue();
        await Assert.That(found).IsTrue();
        await Assert.That(winner.Location.Line).IsEqualTo(9);
    }

    [Test]
    public async Task TryAdd_OfALowerPrecedence_IsIgnored()
    {
        var builder = new XsltTemplateTableBuilder();
        _ = builder.TryAdd(Component("t", 4), 2, out _);

        var added = builder.TryAdd(Component("t", 9), 1, out _);
        var found = builder.Build().TryGet(new XPathQName(string.Empty, "t"), out var winner);

        await Assert.That(added).IsTrue();
        await Assert.That(found).IsTrue();
        await Assert.That(winner.Location.Line).IsEqualTo(4);
    }

    [Test]
    public async Task Build_WithoutTemplates_IsTheEmptyTable()
    {
        var table = new XsltTemplateTableBuilder().Build();

        await Assert.That(table).IsSameReferenceAs(XsltTemplateTable.Empty);
        await Assert.That(table.Count).IsEqualTo(0);
        await Assert.That(table.SlotEnd).IsEqualTo(0);
        await Assert.That(table.TryGet(new XPathQName(string.Empty, "t"), out _)).IsFalse();
    }

    [Test]
    public async Task SlotEnd_IsTheFirstSlotAboveEveryTemplate()
    {
        var builder = new XsltTemplateTableBuilder();
        _ = builder.TryAdd(Component("a", 1, 3, 2), 1, out _);
        _ = builder.TryAdd(Component("b", 2, 3, 5), 1, out _);

        var table = builder.Build();

        await Assert.That(table.Count).IsEqualTo(2);
        await Assert.That(table.SlotEnd).IsEqualTo(8);
    }

    [Test]
    [Arguments(0)]
    [Arguments(XsltFunctionCaller.MaxDepthCeiling + 1)]
    public async Task Caller_WithADepthOutsideTheRange_IsRejected(int depth)
    {
        using var run = new MiniRun();

        await Assert
            .That(() => new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder(), depth))
            .Throws<System.ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task WithParam_OutsideACall_IsMisplaced()
    {
        var problems = new FakeProblemSink();
        var element = Declaration(X("with-param", 5, A("name", "x")));
        var scope = new QueryStaticScope([], [], null, SchematronEdition.Iso2016);
        var context = new XsltCompileContext(element, scope, static _ => null, problems);

        var compiled = new XsltWithParamInstruction().TryCompile(context, out _, out var problem);

        await Assert.That(compiled).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(default(DiagnosticCode));
        await Assert.That(problems.Problems.Single().Constraint).IsEqualTo("XTSE0010");
    }

    [Test]
    public async Task Call_OnARunThatCannotCallTemplates_IsTheUnsupportedConstructError()
    {
        var executable = new XsltCallTemplateExecutable(
            new XPathQName(string.Empty, "t"),
            "t",
            [],
            0,
            new DocumentLocation(null, 2, 3)
        );
        using var query = new FakeQueryRun();
        var frame = new XsltFrame(query);

        var status = executable.TryExecute(frame, new FakeSequenceSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task Call_OfATemplateThatTheTableLacks_IsXTSE0650()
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
        var executable = new XsltCallTemplateExecutable(
            new XPathQName(string.Empty, "t"),
            "t",
            [],
            0,
            new DocumentLocation(null, 2, 3)
        );
        var frame = new XsltFrame(run);

        var status = executable.TryExecute(frame, new FakeSequenceSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Constraint).IsEqualTo("XTSE0650");
    }

    private sealed class OkExecutable : XsltExecutable
    {
        internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink) => QueryStatus.Ok;
    }

    [Test]
    public async Task BoundValue_OnARunThatCannotHoldValues_IsTheUnsupportedConstructError()
    {
        var value = new XsltBoundValue("x", 0, new OkExecutable(), null, 1, new DocumentLocation(null, 2, 3));
        using var query = new FakeQueryRun();
        var frame = new XsltFrame(query);

        var status = value.TryEvaluate(frame, new FakeSequenceSink(), out _);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task Declaration_WhenExecuted_ProducesNothing()
    {
        var declaration = new XsltTemplateDeclaration(Component("t", 1));
        using var query = new FakeQueryRun();
        var sink = new FakeSequenceSink();

        var status = declaration.TryExecute(new XsltFrame(query), sink);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(declaration.Component.DisplayName).IsEqualTo("t");
    }

    [Test]
    public async Task Call_WhenAFunctionCallHoldsTheSharedDepth_StopsWithTheLimitCode()
    {
        using var run = new MiniRun();
        var depth = new XsltCallDepth(2);
        var functions = new XsltFunctionCaller(
            run,
            new RecordingSlotBinder(),
            new SpanInterningNameTable(100),
            default,
            depth: depth
        );
        var templates = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder(), depth: depth);
        depth.Enter();
        depth.Enter();
        var frame = new XsltFrame(run);

        var status = templates.TryCall(Component("t", 1, slotCount: 0), frame, new FakeSequenceSink(), []);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
        await Assert.That(functions.Depth).IsEqualTo(2);
        await Assert.That(templates.Depth).IsEqualTo(2);
    }

    [Test]
    public async Task Call_WithinTheSharedDepth_RunsAndReleasesTheCharge()
    {
        using var run = new MiniRun();
        var depth = new XsltCallDepth(2);
        var templates = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder(), depth: depth);
        depth.Enter();
        var frame = new XsltFrame(run);

        var status = templates.TryCall(Component("t", 1, slotCount: 0), frame, new FakeSequenceSink(), []);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(depth.Current).IsEqualTo(1);
    }

    [Test]
    [Arguments(0)]
    [Arguments(XsltFunctionCaller.MaxDepthCeiling + 1)]
    public async Task CallDepth_WithALimitOutsideTheRange_IsRejected(int max) =>
        await Assert.That(() => new XsltCallDepth(max)).Throws<System.ArgumentOutOfRangeException>();

    [Test]
    public async Task BuiltIn_MoreChildrenThanTheSequenceLimit_IsTheCodedLimitError()
    {
        using var run = new MiniRun();
        var caller = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder());
        var frame = new XsltFrame(run) { MaxSequenceLength = 3 };
        using var items = new ItemBuffer(3);
        items.Item(XdmItem.FromNode(PatternTree.Build(PatternTree.Wide(5))));

        var status = caller.TryApply(frame, new FakeSequenceSink(), items, null, [], new DocumentLocation(null, 2, 3));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task BuiltIn_ExactlyTheSequenceLimitOfChildren_Runs()
    {
        using var run = new MiniRun();
        var caller = new XsltTemplateCaller(XsltTemplateTable.Empty, run, new RecordingSlotBinder());
        var frame = new XsltFrame(run) { MaxSequenceLength = 5 };
        using var items = new ItemBuffer(5);
        items.Item(XdmItem.FromNode(PatternTree.Build(PatternTree.Wide(5))));

        var status = caller.TryApply(frame, new FakeSequenceSink(), items, null, [], new DocumentLocation(null, 2, 3));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
    }
}
