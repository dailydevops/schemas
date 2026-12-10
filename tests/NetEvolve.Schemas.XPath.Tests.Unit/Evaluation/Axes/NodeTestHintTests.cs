namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Axes;

using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Evaluation.Axes;

public class NodeTestHintTests
{
    private static SpanInterningNameTable Table(params string[] names)
    {
        var table = new SpanInterningNameTable(64);
        foreach (var name in names)
        {
            _ = table.Intern(name);
        }

        return table;
    }

    [Test]
    public async Task Bind_WithHints_RemembersTheSymbolsAndReusesThemOnATableWithTheSameLayout()
    {
        var test = XPathNodeTest.Element("item", "urn:long");
        var first = Table("urn:long", "item");
        int local = 0,
            ns = 0;

        _ = test.Bind(first, ref local, ref ns);
        await Assert.That(local).IsEqualTo(first.Intern("item").Value);
        await Assert.That(ns).IsEqualTo(first.Intern("urn:long").Value);

        var second = Table("urn:long", "item");
        await Assert.That(test.Bind(second, ref local, ref ns).Equals(test.Bind(second))).IsTrue();
    }

    [Test]
    public async Task Bind_WithHintsFromATableThatAssignsOtherSymbols_FallsBackAndUpdatesTheHints()
    {
        var test = XPathNodeTest.Element("item", "urn:long");
        var first = Table("urn:long", "item");
        var second = Table("other", "item", "urn:long");
        var third = Table("x");
        int local = 0,
            ns = 0;

        _ = test.Bind(first, ref local, ref ns);
        await Assert.That(test.Bind(second, ref local, ref ns).Equals(test.Bind(second))).IsTrue();
        await Assert.That(local).IsEqualTo(second.Intern("item").Value);
        await Assert.That(ns).IsEqualTo(second.Intern("urn:long").Value);

        // A hint beyond the table and a name the table does not contain never match.
        await Assert.That(test.Bind(third, ref local, ref ns).Equals(test.Bind(third))).IsTrue();
    }
}
