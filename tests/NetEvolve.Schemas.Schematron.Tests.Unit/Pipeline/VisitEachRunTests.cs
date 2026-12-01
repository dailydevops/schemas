namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The <c>visit-each</c> attribute of a rule (#387): the rule runs on every node the expression selects, relative to each context node.</summary>
public class VisitEachRunTests
{
    private const string Attributes = " queryBinding=\"xslt2\" schematronEdition=\"2025\"";

    private static string Schema(string rule, string extraPattern = "") =>
        Wrap("<pattern id=\"p\">" + rule + "</pattern>" + extraPattern, Attributes);

    private static string[] Locations(string schema, string instance) =>
        [.. Validate(Build(schema), instance).Issues.Select(issue => issue.Location.ToString())];

    [Test]
    public async Task VisitEach_ReportsAtTheVisitedNode()
    {
        var schema = Schema("<rule context=\"/doc\" visit-each=\"item\"><assert test=\"@ok\">fail</assert></rule>");

        var result = Validate(Build(schema), "<doc><item ok=\"1\"/><item/></doc>");

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Location.ToString()).IsEqualTo("file:///invoice.xml(1,20)");
    }

    [Test]
    public async Task VisitEach_IsRelativeToEveryContextNode()
    {
        var schema = Schema("<rule context=\"g\" visit-each=\"i\"><assert test=\"@ok\">fail</assert></rule>");

        var messages = Validate(Build(schema), "<r><g><i ok='1'/><i/></g><g><i/><i/></g></r>").Issues.Count;

        await Assert.That(messages).IsEqualTo(3);
    }

    [Test]
    public async Task VisitEach_LetIsEvaluatedWithTheVisitedNodeAsContext()
    {
        var schema = Schema(
            "<rule context=\"/doc\" visit-each=\"item\"><let name=\"v\" value=\"string(@n)\"/><assert test=\"$v = 'a'\">fail</assert></rule>"
        );

        var result = Validate(Build(schema), "<doc><item n=\"a\"/><item n=\"b\"/></doc>");

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Location.ToString()).IsEqualTo("file:///invoice.xml(1,19)");
    }

    [Test]
    public async Task VisitEach_OnlyContextNodesCountAsMatched()
    {
        // The visited item is not a matched node, so the later rule of the same pattern still fires on it.
        var schema = Schema(
            "<rule context=\"/doc\" visit-each=\"item\"><assert test=\"true()\">x</assert></rule>"
                + "<rule context=\"item\"><assert test=\"false()\">later</assert></rule>"
        );

        var result = Validate(Build(schema), "<doc><item/></doc>");

        await Assert.That(result.Issues.Count).IsEqualTo(1);
        await Assert.That(result.Issues[0].Message).Contains("later");
    }

    [Test]
    public async Task VisitEach_EmptySelection_FiresNothing()
    {
        var schema = Schema("<rule context=\"/doc\" visit-each=\"none\"><assert test=\"false()\">fail</assert></rule>");

        await Assert.That(Locations(schema, "<doc><item/></doc>")).IsEmpty();
    }

    [Test]
    public async Task VisitEach_ThatDoesNotCompile_FailsTheBuild()
    {
        var schema = Schema("<rule context=\"/doc\" visit-each=\"(\"><assert test=\"true()\">x</assert></rule>");

        await Assert.That(() => Build(schema)).Throws<SchemaCompilationException>();
    }
}
