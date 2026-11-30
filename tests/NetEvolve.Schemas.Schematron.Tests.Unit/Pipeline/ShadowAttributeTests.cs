namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>Shadow attributes (<c>_attribute</c>, XSLT 3.0 section 3.13, #1636): a static value template that takes the place of the attribute.</summary>
public class ShadowAttributeTests
{
    private const string Attributes =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Schema(string declarations, string test) =>
        Wrap(
            Ns
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private static async Task Holds(string declarations, string test) =>
        await Assert
            .That(
                Validate(Builder(Schema(declarations, test), "file:///schemas/rules.sch").BuildNow(), "<doc/>").IsValid
            )
            .IsTrue()
            .Because(test);

    private static async Task Fails(string declarations, string code)
    {
        var failure = BuildFailure(Schema(declarations, "true()"), "file:///schemas/rules.sch");

        await Assert.That(failure.Message).Contains(code);
    }

    private static string Param(string name, string select) =>
        $"<xsl:param name=\"{name}\" static=\"yes\" select=\"{select}\"/>";

    [Test]
    public async Task Select_FromAStaticParameter_IsTheExpression() =>
        await Holds(
            Param("e", "'1 + 1'") + "<xsl:function name=\"f:x\"><xsl:sequence _select=\"{$e}\"/></xsl:function>",
            "f:x() = 2"
        );

    [Test]
    public async Task Select_WithoutABracket_IsTheLiteralText() =>
        await Holds("<xsl:function name=\"f:x\"><xsl:sequence _select=\"1 + 2\"/></xsl:function>", "f:x() = 3");

    [Test]
    public async Task Select_WithEscapedBrackets_KeepsTheBrackets() =>
        await Holds("<xsl:function name=\"f:x\"><xsl:sequence _select=\"'a{{b}}'\"/></xsl:function>", "f:x() = 'a{b}'");

    [Test]
    public async Task Select_WithABracketInAStringLiteral_DoesNotEndTheExpression() =>
        await Holds("<xsl:function name=\"f:x\"><xsl:sequence _select=\"'{'}'}'\"/></xsl:function>", "f:x() = '}'");

    [Test]
    public async Task Select_WithASequence_JoinsTheItemsWithASpace() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:sequence _select=\"'{(1, 2)}'\"/></xsl:function>",
            "f:x() = '1 2'"
        );

    [Test]
    public async Task Name_OfAFunction_IsTheEvaluatedValue() =>
        await Holds(
            Param("n", "'x'") + "<xsl:function _name=\"f:{$n}\"><xsl:sequence select=\"7\"/></xsl:function>",
            "f:x() = 7"
        );

    [Test]
    public async Task Name_OfAStaticParameter_IsDeclaredUnderTheEvaluatedName() =>
        await Holds(
            "<xsl:param _name=\"{'m'}\" static=\"yes\" select=\"'a'\"/>"
                + "<xsl:function name=\"f:x\" use-when=\"$m = 'a'\"><xsl:sequence select=\"1\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task UseWhen_Shadowed_ChoosesTheDeclaration() =>
        await Holds(
            Param("use", "'false()'")
                + "<xsl:function name=\"f:x\" _use-when=\"{$use}\"><xsl:sequence select=\"1\"/></xsl:function>"
                + "<xsl:function name=\"f:x\"><xsl:sequence select=\"2\"/></xsl:function>",
            "f:x() = 2"
        );

    [Test]
    public async Task UseWhen_ShadowedOnANestedInstruction_ChoosesTheInstruction() =>
        await Holds(
            Param("use", "'true()'")
                + "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\" _use-when=\"{$use}\"/><xsl:sequence select=\"2\" _use-when=\"false()\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task ShadowAttribute_InAnExcludedSubtree_IsNotEvaluated() =>
        await Holds(
            "<xsl:function name=\"f:y\" use-when=\"false()\"><xsl:sequence _select=\"{$missing}\"/></xsl:function>"
                + "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\"/><xsl:sequence select=\"2\" use-when=\"false()\"><xsl:sequence _select=\"{$missing}\"/></xsl:sequence></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task LiteralResultElement_ShadowedUseWhen_RemovesTheElement() =>
        await Holds(
            Param("use", "'false()'")
                + "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><a xsl:_use-when=\"{$use}\"/><b/></xsl:variable><xsl:sequence select=\"count($v/*)\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task LiteralResultElement_ShadowedExpandText_ExpandsTheText() =>
        await Holds(
            Param("on", "'yes'")
                + "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><a xmlns=\"\" xsl:_expand-text=\"{$on}\">{1 + 1}</a></xsl:variable><xsl:sequence select=\"string($v/a)\"/></xsl:function>",
            "f:x() = '2'"
        );

    [Test]
    public async Task LiteralResultElement_ShadowedXPathDefaultNamespace_AppliesTheNamespace() =>
        await Holds(
            Param("ns", "'urn:d'")
                + "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><d:a xmlns:d=\"urn:d\"/></xsl:variable><xsl:sequence _xpath-default-namespace=\"{$ns}\" select=\"count($v/a)\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task LiteralResultElement_ShadowedStandardAttribute_IsAccepted() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><a xmlns=\"\" xsl:_version=\"{'3.0'}\"/></xsl:variable><xsl:sequence select=\"count($v/a)\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task LiteralResultElement_ShadowedUseAttributeSets_FailsTheBuild() =>
        await Fails(
            "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><a xsl:_use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"1\"/></xsl:function>",
            "NES3"
        );

    [Test]
    public async Task LiteralResultElement_UnprefixedUnderscoreAttribute_IsAnOrdinaryAttribute() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:variable name=\"v\"><a xmlns=\"\" _b=\"{1 + 1}\"/></xsl:variable><xsl:sequence select=\"string($v/a/@_b)\"/></xsl:function>",
            "f:x() = '2'"
        );

    [Test]
    public async Task ShadowAttribute_WithThePlainAttribute_FailsTheBuild() =>
        await Fails(
            "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\" _select=\"2\"/></xsl:function>",
            "shadow attribute '_select'"
        );

    [Test]
    public async Task ShadowAttribute_ReadingANonStaticVariable_FailsTheBuild() =>
        await Fails(
            "<xsl:variable name=\"o\" select=\"1\"/><xsl:function name=\"f:x\"><xsl:sequence _select=\"{$o}\"/></xsl:function>",
            "NES3"
        );

    [Test]
    public async Task ShadowAttribute_WithAFailingExpression_FailsTheBuild() =>
        await Fails("<xsl:function name=\"f:x\"><xsl:sequence _select=\"{1 div 'a'}\"/></xsl:function>", "NES3");

    [Test]
    public async Task ShadowAttribute_WithAStaticValueThatFails_FailsTheBuild() =>
        await Fails(
            "<xsl:param name=\"r\" static=\"yes\" required=\"yes\"/><xsl:function name=\"f:x\"><xsl:sequence _select=\"{$r}\"/></xsl:function>",
            "NES3111"
        );

    [Test]
    public async Task ShadowAttribute_WithAnUnclosedBracket_FailsTheBuild() =>
        await Fails("<xsl:function name=\"f:x\"><xsl:sequence _select=\"{1\"/></xsl:function>", "left curly bracket");

    [Test]
    public async Task ShadowAttribute_WithAnUnopenedBracket_FailsTheBuild() =>
        await Fails("<xsl:function name=\"f:x\"><xsl:sequence _select=\"1}\"/></xsl:function>", "right curly bracket");

    [Test]
    public async Task ShadowAttribute_WithAnExpressionThatDoesNotParse_FailsTheBuild() =>
        await Fails("<xsl:function name=\"f:x\"><xsl:sequence _select=\"{1 +}\"/></xsl:function>", "NES3");

    [Test]
    public async Task ShadowAttribute_WithAValueThatHasNoTextForm_FailsTheBuild() =>
        await Fails("<xsl:function name=\"f:x\"><xsl:sequence _select=\"{concat#2}\"/></xsl:function>", "NES3");
}
