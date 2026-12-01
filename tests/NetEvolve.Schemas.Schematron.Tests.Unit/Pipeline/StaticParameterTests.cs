namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>Static parameters and variables (<c>static="yes"</c>, XSLT 3.0 section 9.6, #1524) and the remaining <c>use-when</c> positions.</summary>
public class StaticParameterTests
{
    private const string Attributes =
        " queryBinding=\"xslt3\" schematronEdition=\"2025\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\"";

    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private const string TwoFunctions =
        "<xsl:function name=\"f:x\" use-when=\"$mode = 'a'\"><xsl:sequence select=\"1\"/></xsl:function>"
        + "<xsl:function name=\"f:x\" use-when=\"$mode != 'a'\"><xsl:sequence select=\"2\"/></xsl:function>";

    private static string Schema(string declarations, string test) =>
        Wrap(
            Ns
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            Attributes
        );

    private static async Task Holds(string declarations, string test, string? mode = null)
    {
        var builder = Builder(Schema(declarations, test), "file:///schemas/rules.sch");
        if (mode is not null)
        {
            _ = builder.WithParameter("mode", mode);
        }

        await Assert.That(Validate(builder.BuildNow(), "<doc/>").IsValid).IsTrue().Because(test);
    }

    private static async Task Fails(string declarations, string code)
    {
        var failure = BuildFailure(Schema(declarations, "true()"), "file:///schemas/rules.sch");

        await Assert.That(failure.Message).Contains(code);
    }

    [Test]
    public async Task StaticVariable_InAUseWhenCondition_ChoosesTheDeclaration() =>
        await Holds($"<xsl:variable name=\"mode\" static=\"yes\" select=\"'a'\"/>{TwoFunctions}", "f:x() = 1");

    [Test]
    public async Task StaticParameter_DefaultValue_ChoosesTheDeclaration() =>
        await Holds($"<xsl:param name=\"mode\" static=\"yes\" select=\"'b'\"/>{TwoFunctions}", "f:x() = 2");

    [Test]
    public async Task StaticParameter_ValueFromTheBuilder_OverridesTheDefault() =>
        await Holds($"<xsl:param name=\"mode\" static=\"yes\" select=\"'b'\"/>{TwoFunctions}", "f:x() = 1", "a");

    [Test]
    public async Task StaticParameter_Required_TakesTheValueOfTheBuilder() =>
        await Holds($"<xsl:param name=\"mode\" static=\"yes\" required=\"yes\"/>{TwoFunctions}", "f:x() = 2", "z");

    [Test]
    public async Task StaticParameter_RequiredWithoutAValue_FailsTheBuild() =>
        await Fails($"<xsl:param name=\"mode\" static=\"yes\" required=\"yes\"/>{TwoFunctions}", "NES3111");

    [Test]
    public async Task StaticParameter_TypedValue_IsConvertedBeforeTheCondition() =>
        await Holds(
            "<xsl:param name=\"n\" static=\"yes\" as=\"xs:integer\" select=\"1\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:x\" use-when=\"$n gt 1\"><xsl:sequence select=\"1\"/></xsl:function>"
                + "<xsl:function name=\"f:x\" use-when=\"$n le 1\"><xsl:sequence select=\"2\"/></xsl:function>",
            "f:x() = 2"
        );

    [Test]
    public async Task StaticParameter_TypedCallerValue_IsConvertedBeforeTheCondition() =>
        await Holds(
            "<xsl:param name=\"mode\" static=\"yes\" as=\"xs:integer\" select=\"1\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:x\" use-when=\"$mode gt 1\"><xsl:sequence select=\"1\"/></xsl:function>"
                + "<xsl:function name=\"f:x\" use-when=\"$mode le 1\"><xsl:sequence select=\"2\"/></xsl:function>",
            "f:x() = 1",
            "5"
        );

    [Test]
    public async Task StaticVariable_ReadingAnEarlierStaticParameter_IsEvaluatedAtBuild() =>
        await Holds(
            "<xsl:param name=\"a\" static=\"yes\" select=\"'x'\"/><xsl:variable name=\"mode\" static=\"yes\" select=\"concat($a, 'y')\"/>"
                + "<xsl:function name=\"f:x\" use-when=\"$mode = 'xy'\"><xsl:sequence select=\"1\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task StaticVariable_IsAlsoAnOrdinaryGlobal() =>
        await Holds("<xsl:variable name=\"mode\" static=\"yes\" select=\"'a'\"/>", "$mode = 'a'");

    [Test]
    public async Task StaticVariable_InANestedPosition_ChoosesTheInstruction() =>
        await Holds(
            "<xsl:variable name=\"mode\" static=\"yes\" select=\"'a'\"/>"
                + "<xsl:function name=\"f:x\"><xsl:sequence select=\"1\" use-when=\"$mode = 'a'\"/><xsl:sequence select=\"2\" use-when=\"$mode = 'b'\"/></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task StaticAttribute_WithNo_IsAnOrdinaryGlobal() =>
        await Holds("<xsl:variable name=\"mode\" static=\"no\" select=\"'a'\"/>", "$mode = 'a'");

    [Test]
    public async Task StaticAttribute_NotABoolean_FailsTheBuild() =>
        await Fails("<xsl:variable name=\"mode\" static=\"maybe\" select=\"'a'\"/>", "NES3");

    [Test]
    public async Task StaticVariable_ReadingANonStaticVariable_FailsTheBuild() =>
        await Fails(
            "<xsl:variable name=\"other\" select=\"'a'\"/><xsl:variable name=\"mode\" static=\"yes\" select=\"$other\"/>",
            "NES3"
        );

    [Test]
    public async Task StaticVariable_WithContent_FailsTheBuild() =>
        await Fails("<xsl:variable name=\"mode\" static=\"yes\">a</xsl:variable>", "NES3");

    [Test]
    public async Task StaticVariable_WithAFailingSelect_FailsTheBuild() =>
        await Fails("<xsl:variable name=\"mode\" static=\"yes\" select=\"1 div 'a'\"/>", "NES3");

    [Test]
    public async Task FunctionParam_WithFalseCondition_IsNotAParameter() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:param name=\"a\"/><xsl:param name=\"b\" use-when=\"false()\"/><xsl:sequence select=\"$a\"/></xsl:function>",
            "f:x(5) = 5"
        );

    [Test]
    public async Task FunctionParam_WithTrueCondition_IsAParameter() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:param name=\"a\"/><xsl:param name=\"b\" use-when=\"true()\"/><xsl:sequence select=\"$a + $b\"/></xsl:function>",
            "f:x(5, 1) = 6"
        );

    [Test]
    public async Task Sort_WithFalseCondition_IsDropped() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:for-each select=\"(3, 1, 2)\"><xsl:sort select=\"1 +\" use-when=\"false()\"/><xsl:sort select=\".\" order=\"descending\"/><xsl:sequence select=\".\"/></xsl:for-each></xsl:function>",
            "string-join(for $i in f:x() return string($i), '') = '321'"
        );

    [Test]
    public async Task AnalyzeString_ChildWithFalseCondition_IsDropped() =>
        await Holds(
            "<xsl:function name=\"f:x\"><xsl:analyze-string select=\"'ab'\" regex=\"a\"><xsl:matching-substring use-when=\"false()\"><xsl:sequence select=\"9\"/></xsl:matching-substring><xsl:non-matching-substring><xsl:sequence select=\"1\"/></xsl:non-matching-substring></xsl:analyze-string></xsl:function>",
            "f:x() = 1"
        );

    [Test]
    public async Task AnalyzeString_ChildWithFailingCondition_FailsTheBuild() =>
        await Fails(
            "<xsl:function name=\"f:x\"><xsl:analyze-string select=\"'ab'\" regex=\"a\"><xsl:matching-substring use-when=\"1 +\"><xsl:sequence select=\"9\"/></xsl:matching-substring></xsl:analyze-string></xsl:function>",
            "NES3202"
        );

    [Test]
    public async Task Sort_WithFailingCondition_FailsTheBuild() =>
        await Fails(
            "<xsl:function name=\"f:x\"><xsl:for-each select=\"(3, 1)\"><xsl:sort select=\".\" use-when=\"1 +\"/><xsl:sequence select=\".\"/></xsl:for-each></xsl:function>",
            "NES3202"
        );

    [Test]
    public async Task FunctionParam_WithFailingCondition_FailsTheBuild() =>
        await Fails(
            "<xsl:function name=\"f:x\"><xsl:param name=\"a\" use-when=\"1 +\"/><xsl:sequence select=\"1\"/></xsl:function>",
            "NES3202"
        );
}
