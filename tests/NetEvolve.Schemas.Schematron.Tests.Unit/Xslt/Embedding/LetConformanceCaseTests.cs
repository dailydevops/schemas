namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core.TestTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding.EmbeddingNodes;

/// <summary>
/// The case of the Schematron conformance suite <c>iso-rule-based-validation/let-value-element-content.xml</c>, as far as this package
/// reaches it: a <see langword="let"/> whose content is an <c>xsl:message</c> with <c>terminate="yes"</c> and the text after it. The case
/// parses, the value is the sequence of the child nodes (the message element and the text node, maintainer decision of #877), nothing
/// terminates, so <c>count($foobar[self::xsl:message]) = 1</c> holds, and the string value of the first item contains the text of the
/// message.
/// </summary>
public class LetConformanceCaseTests
{
    private static SchematronLet ParseCase()
    {
        var (schema, problems, _) = CoreParserFixture.Parse(
            E(
                "schema",
                1,
                1,
                E("ns", 2, 3, A("prefix", "xsl"), A("uri", XsltNamespace)),
                E(
                    "let",
                    3,
                    3,
                    A("name", "foobar"),
                    Xsl("message", 4, 7, A("terminate", "yes"), "This should NOT terminate the program"),
                    "ß\n      "
                ),
                E("pattern", 5, 3, E("rule", 6, 5, A("context", "/"), E("report", 7, 7, A("test", "true()"))))
            )
        );

        return problems.Count == 0 && schema is not null
            ? schema.Lets[0]
            : throw new System.InvalidOperationException("The case must parse.");
    }

    [Test]
    public async Task LetValueElementContent_ParsesWithoutAProblem()
    {
        var let = ParseCase();

        await Assert.That(let.Name).IsEqualTo("foobar");
        await Assert.That(let.Content!.Count).IsEqualTo(2);
    }

    [Test]
    public async Task LetValueElementContent_IsTheChildNodesWithTheMessageAsAnElement_AndDoesNotTerminate()
    {
        using var run = new MiniRun();

        var status = new EmbeddedContent().TryBindLetContent(run, 0, null, ParseCase().Content!, out var problem);

        _ = run.TryGetValue(0, out var value);
        _ = value[0].TryGetNode(out var message);
        _ = value[1].TryGetNode(out var text);
        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(problem.Code).IsEqualTo(default(DiagnosticCode));
        await Assert.That(value.Count).IsEqualTo(2);
        await Assert.That(message.Kind).IsEqualTo(XdmNodeKind.Element);
        await Assert.That(message.StringValue()).IsEqualTo("This should NOT terminate the program");
        await Assert.That(text.Kind).IsEqualTo(XdmNodeKind.Text);
    }

    [Test]
    public async Task LetValueElementContent_StringValue_ContainsTheTextOfTheMessage()
    {
        using var run = new MiniRun();
        _ = new EmbeddedContent().TryBindLetContent(run, 0, null, ParseCase().Content!, out _);

        _ = run.TryGetValue(0, out var value);
        _ = value[0].TryGetNode(out var message);
        _ = value[1].TryGetNode(out var text);

        await Assert.That(message.StringValue()).Contains("NOT terminate");
        await Assert.That(text.StringValue()).Contains("ß");
    }
}
