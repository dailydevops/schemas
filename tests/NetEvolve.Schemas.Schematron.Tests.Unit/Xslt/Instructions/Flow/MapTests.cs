namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions.FunctionTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow.Fl;

/// <summary>
/// <c>xsl:map</c> and <c>xsl:map-entry</c> (XSLT 3.0 sections 22.1.1 and 22.1.2): an entry is a map of one key, the map instruction
/// merges the maps of its content, and a shared key is XTDE3365.
/// </summary>
public class MapTests
{
    private static string Show(XdmItem item) =>
        item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
        : item.TryGetString(out var text) ? text ?? string.Empty
        : item.TryGetFunction(out var function) && function is XdmMap map ? Show(map)
        : item.Kind.ToString();

    private static string Show(XdmMap map)
    {
        var parts = new List<string>();
        foreach (var entry in map.Entries())
        {
            var values = new List<string>();
            for (var i = 0; i < entry.Value.Count; i++)
            {
                values.Add(Show(entry.Value[i]));
            }

            parts.Add(Show(entry.Key) + "=[" + string.Join(",", values) + "]");
        }

        parts.Sort(StringComparer.Ordinal);
        return "{" + string.Join(";", parts) + "}";
    }

    private sealed record Outcome(FlowHarness Harness, string Items, QueryStatus Status);

    private static Outcome Run(XmlElem element)
    {
        var harness = new FlowHarness(element);
        var sink = new ItemSequenceSink(SinkTestSupport.NewTable());
        var status = harness.Executable is null ? QueryStatus.Problem : harness.Execute(sink);
        var result = sink.Result;
        var shown = new List<string>();
        for (var i = 0; i < result.Count; i++)
        {
            shown.Add(Show(result[i]));
        }

        return new Outcome(harness, string.Join("|", shown), status);
    }

    [Test]
    public async Task MapEntry_KeyAndSelect_IsAMapOfOneEntry()
    {
        var run = Run(MapEntry("'a'", "(1, 2)", 10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{a=[1,2]}");
    }

    [Test]
    public async Task MapEntry_WithoutValue_IsAnEmptySequence()
    {
        var run = Run(MapEntry("1", null, 10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{1=[]}");
    }

    [Test]
    public async Task MapEntry_ContentIsTheValue()
    {
        var run = Run(MapEntry("'k'", null, 10, Seq("(3, 4)", 11)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{k=[3,4]}");
    }

    [Test]
    public async Task MapEntry_WithoutKey_IsACompileError()
    {
        var harness = new FlowHarness(MapEntry(null, "1", 10));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3005");
    }

    [Test]
    public async Task MapEntry_SelectAndContent_IsACompileError()
    {
        var harness = new FlowHarness(MapEntry("1", "2", 10, Seq("3", 11)));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3003/XTSE3280");
    }

    [Test]
    public async Task MapEntry_KeyOfTwoItems_IsAnError()
    {
        var run = Run(MapEntry("(1, 2)", "1", 10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.Harness.Frame.TakeProblem().Constraint).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task MapEntry_KeyThatFails_IsAProblem()
    {
        var run = Run(MapEntry("1 idiv 0", "1", 10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.Harness.Frame.TakeProblem().Constraint).IsEqualTo("FOAR0001");
    }

    [Test]
    public async Task MapEntry_SelectThatFails_IsAProblem()
    {
        var run = Run(MapEntry("'a'", "1 idiv 0", 10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
    }

    [Test]
    public async Task MapEntry_ContentThatFails_IsAProblem()
    {
        var run = Run(MapEntry("'a'", null, 10, ValueOf("1 idiv 0", null, 11)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
    }

    [Test]
    public async Task MapEntry_ContentThatDoesNotCompile_IsACompileError()
    {
        var harness = new FlowHarness(MapEntry("'a'", null, 10, ValueOf("1", null, 11, Seq("2", 12))));

        await Assert.That(harness.Executable).IsNull();
        await Assert.That(harness.CompileCodes).IsNotEmpty();
    }

    [Test]
    public async Task MapEntry_ValueOverTheSequenceLimit_IsTheCodedLimitError()
    {
        var harness = new FlowHarness(MapEntry("'a'", "(1, 2, 3, 4)", 10));
        harness.Frame.MaxSequenceLength = 3;

        var status = harness.Execute();

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Map_ContentThatFails_IsAProblem()
    {
        var run = Run(MapOf(10, MapEntry("'a'", "1 idiv 0", 11)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
    }

    [Test]
    public async Task Map_ContentThatDoesNotCompile_IsACompileError()
    {
        var harness = new FlowHarness(MapOf(10, ValueOf("1", null, 11, Seq("2", 12))));

        await Assert.That(harness.Executable).IsNull();
    }

    [Test]
    public async Task Map_MergesTheEntries()
    {
        var run = Run(MapOf(10, MapEntry("'a'", "1", 11), MapEntry("'b'", "2", 12)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{a=[1];b=[2]}");
    }

    [Test]
    public async Task Map_Empty_IsTheEmptyMap()
    {
        var run = Run(MapOf(10));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{}");
    }

    [Test]
    public async Task Map_NestedMap_IsTheValueOfAnEntry()
    {
        var run = Run(MapOf(10, MapEntry("'o'", null, 11, MapOf(12, MapEntry("'i'", "1", 13)))));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(run.Items).IsEqualTo("{o=[{i=[1]}]}");
    }

    [Test]
    public async Task Map_DuplicateKey_IsXtde3365()
    {
        var run = Run(MapOf(10, MapEntry("'a'", "1", 11), MapEntry("'a'", "2", 12)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.Harness.Frame.TakeProblem().Constraint).IsEqualTo("XTDE3365");
    }

    [Test]
    public async Task Map_ItemThatIsNoMap_IsXtte3375()
    {
        var run = Run(MapOf(10, Seq("1", 11)));

        await Assert.That(run.Status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(run.Harness.Frame.TakeProblem().Constraint).IsEqualTo("XTTE3375");
    }

    [Test]
    public async Task Map_OnDuplicates_CompilesAsAFunctionItemExpression()
    {
        var harness = new FlowHarness(X("map", 10, A("on-duplicates", "'x'")));

        await Assert.That(harness.CompileCodes).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Map_OnDuplicates_WithARunThatCannotCallFunctions_IsXtde3365()
    {
        var harness = new FlowHarness(
            X("map", 10, A("on-duplicates", "$f"), MapEntry("'a'", "1", 11), MapEntry("'a'", "2", 12)),
            "f"
        );
        harness.Bind("f", XdmMap.Empty.ToSequence());

        var status = harness.Execute(new ItemSequenceSink(SinkTestSupport.NewTable()));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XTDE3365");
    }
}
