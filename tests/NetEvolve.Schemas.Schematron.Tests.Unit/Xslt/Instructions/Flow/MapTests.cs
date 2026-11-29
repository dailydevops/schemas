namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Xml.Contracts;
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
    private sealed class MapSink : ISequenceSink
    {
        internal List<string> Items { get; } = [];

        public SequenceSinkKind Kind => SequenceSinkKind.Items;

        public IXmlSink Content => throw new InvalidOperationException("No content.");

        public void Item(in XdmItem item)
        {
            if (item.TryGetFunction(out var function) && function is XdmMap map)
            {
                Items.Add(Show(map));
            }
            else
            {
                Items.Add("other");
            }
        }

        public void Text(ReadOnlySpan<char> text) { }

        public IXmlSink BeginTree() => throw new InvalidOperationException("No trees.");

        public XdmItem EndTree(IXmlSink tree) => throw new InvalidOperationException("No trees.");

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

        private static string Show(XdmItem item) =>
            item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
            : item.TryGetString(out var text) ? text ?? string.Empty
            : item.TryGetFunction(out var function) && function is XdmMap map ? Show(map)
            : item.Kind.ToString();
    }

    private static (FlowHarness Harness, MapSink Sink, QueryStatus Status) Run(XmlElem element)
    {
        var harness = new FlowHarness(element);
        var sink = new MapSink();
        var status = harness.Executable is null ? QueryStatus.Problem : harness.Execute(sink);
        return (harness, sink, status);
    }

    [Test]
    public async Task MapEntry_KeyAndSelect_IsAMapOfOneEntry()
    {
        var (_, sink, status) = Run(MapEntry("'a'", "(1, 2)", 10));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{a=[1,2]}");
    }

    [Test]
    public async Task MapEntry_WithoutValue_IsAnEmptySequence()
    {
        var (_, sink, status) = Run(MapEntry("1", null, 10));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{1=[]}");
    }

    [Test]
    public async Task MapEntry_ContentIsTheValue()
    {
        var (_, sink, status) = Run(MapEntry("'k'", null, 10, Seq("(3, 4)", 11)));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{k=[3,4]}");
    }

    [Test]
    public async Task MapEntry_WithoutKey_IsACompileError()
    {
        var harness = new FlowHarness(MapEntry(null, "1", 10));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3002");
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
        var (harness, _, status) = Run(MapEntry("(1, 2)", "1", 10));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Map_MergesTheEntries()
    {
        var (_, sink, status) = Run(MapOf(10, MapEntry("'a'", "1", 11), MapEntry("'b'", "2", 12)));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{a=[1];b=[2]}");
    }

    [Test]
    public async Task Map_Empty_IsTheEmptyMap()
    {
        var (_, sink, status) = Run(MapOf(10));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{}");
    }

    [Test]
    public async Task Map_NestedMap_IsTheValueOfAnEntry()
    {
        var (_, sink, status) = Run(MapOf(10, MapEntry("'o'", null, 11, MapOf(12, MapEntry("'i'", "1", 13)))));

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(string.Join("|", sink.Items)).IsEqualTo("{o=[{i=[1]}]}");
    }

    [Test]
    public async Task Map_DuplicateKey_IsXtde3365()
    {
        var (harness, _, status) = Run(MapOf(10, MapEntry("'a'", "1", 11), MapEntry("'a'", "2", 12)));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XTDE3365");
    }

    [Test]
    public async Task Map_ItemThatIsNoMap_IsXtte3375()
    {
        var (harness, _, status) = Run(MapOf(10, Seq("1", 11)));

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(harness.Frame.TakeProblem().Constraint).IsEqualTo("XTTE3375");
    }

    [Test]
    public async Task Map_OnDuplicates_IsUnsupported()
    {
        var harness = new FlowHarness(X("map", 10, A("on-duplicates", "'x'")));

        await Assert.That(harness.CompileCodes).IsEqualTo("NES3204");
    }
}
