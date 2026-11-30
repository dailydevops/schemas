namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Parsing.Core.TestTree;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Embedding.EmbeddingNodes;

/// <summary>
/// The parser keeps <c>xsl:value-of</c> in the content of a <c>property</c> under an XSLT binding as an XSLT content part that holds the
/// source element (#855), skips it under an XPath binding, and still rejects the other XSLT elements and nested Schematron elements.
/// </summary>
public class PropertyXsltContentParseTests
{
    private static (SchematronSchema? Schema, List<SchematronProblem> Problems) Parse(
        string? binding,
        params object[] propertyContent
    )
    {
        object[] root = binding is null
            ? [E("properties", 2, 3, E("property", 3, 5, [A("id", "p1"), .. propertyContent])), E("pattern", 4, 3)]
            :
            [
                A("queryBinding", binding),
                E("properties", 2, 3, E("property", 3, 5, [A("id", "p1"), .. propertyContent])),
                E("pattern", 4, 3),
            ];
        var (schema, problems, _) = CoreParserFixture.Parse(E("schema", 1, 1, root));
        return (schema, problems);
    }

    private static IReadOnlyList<SchematronMessagePart> Parts(SchematronSchema? schema) =>
        schema!.Properties!.Items[0].Message.Parts;

    [Test]
    public async Task ValueOf_InAProperty_IsKeptWithItsSourceElement()
    {
        var (schema, problems) = Parse(null, Xsl("value-of", 3, 20, A("select", "@id")));

        await Assert.That(problems.Count).IsEqualTo(0);
        var parts = Parts(schema);
        await Assert.That(parts.Count).IsEqualTo(1);
        var content = (SchematronXsltContent)parts[0];
        await Assert.That(content.Element.Kind).IsEqualTo(XdmNodeKind.Element);
        await Assert.That(content.Location.Line).IsEqualTo(3);
        await Assert.That(content.Location.Column).IsEqualTo(20);
    }

    [Test]
    public async Task ValueOf_BetweenText_KeepsTheOrderAndDropsFormattingWhiteSpace()
    {
        var (schema, problems) = Parse(
            null,
            "\n  ",
            E("value-of", 3, 5, A("select", "a")),
            "\n  ",
            Xsl("value-of", 4, 5, A("select", "b")),
            "\n  tail \n"
        );

        await Assert.That(problems.Count).IsEqualTo(0);
        var parts = Parts(schema);
        await Assert.That(parts.Count).IsEqualTo(3);
        await Assert.That(parts[0]).IsTypeOf<SchematronValueOf>();
        await Assert.That(parts[1]).IsTypeOf<SchematronXsltContent>();
        await Assert.That(((SchematronText)parts[2]).Text).IsEqualTo("\n  tail \n");
    }

    [Test]
    [Arguments("xpath")]
    [Arguments("xpath2")]
    public async Task ValueOf_UnderAnXPathBinding_IsSkipped(string binding)
    {
        var (schema, problems) = Parse(binding, "text", Xsl("value-of", 3, 20, A("select", "a")));

        await Assert.That(problems.Count).IsEqualTo(0);
        await Assert.That(Parts(schema).Count).IsEqualTo(1);
        await Assert.That(Parts(schema)[0]).IsTypeOf<SchematronText>();
    }

    [Test]
    public async Task ValueOf_WithANestedSchematronElementThatIsNoInlineElement_IsMisplaced()
    {
        var (_, problems) = Parse(null, Xsl("value-of", 3, 20, E("rule", 3, 30)));

        await Assert.That(problems.Count).IsEqualTo(1);
        await Assert.That(problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
        await Assert.That(problems[0].Location.Line).IsEqualTo(3);
    }

    [Test]
    [Arguments("name")]
    [Arguments("value-of")]
    [Arguments("emph")]
    [Arguments("dir")]
    [Arguments("span")]
    public async Task InlineElement_NestedInAnXsltInstruction_IsKept(string local)
    {
        ArgumentNullException.ThrowIfNull(local);

        var (schema, problems) = Parse(null, Xsl("if", 3, 20, A("test", "true()"), E(local, 3, 30)));

        await Assert.That(problems.Count).IsEqualTo(0);
        await Assert.That(Parts(schema)[0]).IsTypeOf<SchematronXsltContent>();
    }

    [Test]
    public async Task InlineElement_NestedInAFormattingElementInAnXsltInstruction_IsKept()
    {
        var (_, problems) = Parse(null, Xsl("if", 3, 20, A("test", "true()"), E("emph", 3, 30, E("name", 3, 40))));

        await Assert.That(problems.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ValueOf_InsideAnEmphasisOfAProperty_IsMisplaced()
    {
        var (_, problems) = Parse(null, E("emph", 3, 20, Xsl("value-of", 3, 30, A("select", "a"))));

        await Assert.That(problems.Count).IsEqualTo(1);
        await Assert.That(problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
    }

    [Test]
    [Arguments("element")]
    [Arguments("attribute")]
    [Arguments("text")]
    [Arguments("comment")]
    [Arguments("processing-instruction")]
    [Arguments("copy")]
    public async Task ConstructionInstruction_InAProperty_IsKept(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var (schema, problems) = Parse(null, Xsl(name, 3, 20));

        await Assert.That(problems.Count).IsEqualTo(0);
        await Assert.That(Parts(schema)[0]).IsTypeOf<SchematronXsltContent>();
    }

    [Test]
    public async Task LiteralResultElement_InAProperty_IsKeptWithItsSourceElement()
    {
        var (schema, problems) = Parse(null, Foreign("e", 3, 20, "t"));

        await Assert.That(problems.Count).IsEqualTo(0);
        await Assert.That(Parts(schema)[0]).IsTypeOf<SchematronXsltContent>();
    }

    [Test]
    [Arguments("xpath")]
    [Arguments("xpath2")]
    public async Task LiteralResultElement_UnderAnXPathBinding_IsSkipped(string binding)
    {
        var (schema, problems) = Parse(binding, "text", Foreign("e", 3, 20, "t"));

        await Assert.That(problems.Count).IsEqualTo(0);
        await Assert.That(Parts(schema).Count).IsEqualTo(1);
        await Assert.That(Parts(schema)[0]).IsTypeOf<SchematronText>();
    }
}
