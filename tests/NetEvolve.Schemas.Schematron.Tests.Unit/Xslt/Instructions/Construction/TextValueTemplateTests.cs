namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Construction;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Text value templates (XSLT 3.0 section 5.6.2): <c>expand-text</c> turns the curly brackets of a text node into expressions.</summary>
public class TextValueTemplateTests
{
    private const string Yes = "exclude-result-prefixes=\"#all\" expand-text=\"yes\"";

    private static ConstructionHarness Create(string fragment, string root = Yes)
    {
        var harness = new ConstructionHarness(fragment, root, ["x"]);
        harness.Bind("x", XdmSequence.Create(XdmItem.FromInteger(1)));
        return harness;
    }

    [Test]
    public async Task ExpandTextYes_OnTheRoot_EvaluatesTheExpressionsAndTheEscapes() =>
        await Assert.That(Create("<out>a{$x}b{{c}}d{(1,2)}</out>").Tree()).IsEqualTo("<out>a1b{c}d1 2</out>");

    [Test]
    public async Task ExpandText_ByDefault_KeepsTheBracketsLiteral() =>
        await Assert
            .That(Create("<out>a{$x}b</out>", "exclude-result-prefixes=\"#all\"").Tree())
            .IsEqualTo("<out>a{$x}b</out>");

    [Test]
    public async Task ExpandTextNo_InsideYes_KeepsTheBracketsLiteral() =>
        await Assert
            .That(Create("<out xsl:expand-text=\"no\">{$x}<i xsl:expand-text=\"yes\">{$x}</i></out>").Tree())
            .IsEqualTo("<out>{$x}<i>1</i></out>");

    [Test]
    public async Task ExpandTextYes_OnAnXsltElement_AppliesToItsContent() =>
        await Assert
            .That(
                Create("<xsl:if test=\"true()\" expand-text=\"yes\">v{$x}</xsl:if>", "exclude-result-prefixes=\"#all\"")
                    .Tree()
            )
            .IsEqualTo("v1");

    [Test]
    public async Task ExpandText_InsideXslText_IsNotExpanded() =>
        await Assert.That(Create("<out><xsl:text>{$x}</xsl:text></out>").Tree()).IsEqualTo("<out>{$x}</out>");

    [Test]
    [Arguments("<out>}</out>", "NES3006/XTSE0370")]
    [Arguments("<out>{</out>", "NES3006/XTSE0350")]
    [Arguments("<out xsl:expand-text=\"maybe\">x</out>", "NES3006/XTSE0020")]
    public async Task ExpandText_WithAProblem_IsReported(string fragment, string codes) =>
        await Assert.That(Create(fragment).CompileCodes).IsEqualTo(codes);
}
