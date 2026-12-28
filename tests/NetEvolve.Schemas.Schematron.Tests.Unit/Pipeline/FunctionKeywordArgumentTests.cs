namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Keyword arguments (<c>name := value</c>) in calls of stylesheet functions under the <c>xslt4</c> binding (XSLT 4.0 draft, "Stylesheet
/// functions", XPath 4.0, "Static Function Calls", #3081): any order, a skipped optional parameter in the middle, and the static error
/// "no function matches" for an unknown name, a name given twice, a parameter that a positional argument supplies, and a missing
/// required parameter. Under <c>xslt3</c> nothing changes.
/// </summary>
public class FunctionKeywordArgumentTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    // Three parameters: one required, then two optional with distinct defaults, so the result tells which value each one took.
    private const string Volume =
        "<xsl:function name=\"f:box\" as=\"xs:integer\"><xsl:param name=\"w\" as=\"xs:integer\"/>"
        + "<xsl:param name=\"h\" as=\"xs:integer\" required=\"no\" select=\"10\"/>"
        + "<xsl:param name=\"d\" as=\"xs:integer\" required=\"no\" select=\"100\"/>"
        + "<xsl:sequence select=\"$w * 1000000 + $h * 1000 + $d\"/></xsl:function>";

    private static string Principal(string body, string test, string binding = "xslt4") =>
        Wrap(
            Ns
                + body
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static async Task AssertValid(string test, string body = Volume)
    {
        var result = Validate(Build(Principal(body, test)), "<a><b>x</b></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    [Test]
    public async Task Keywords_InAnotherOrder_BindByName() =>
        await AssertValid("f:box(d := 3, w := 1, h := 2) = 1002003");

    [Test]
    public async Task Keywords_AfterAPositionalArgument_BindTheRest() =>
        await AssertValid("f:box(1, d := 3) = 1010003 and f:box(1, h := 2) = 1002100");

    [Test]
    public async Task Keywords_SkippingAnOptionalParameterInTheMiddle_TakeItsDefault() =>
        await AssertValid("f:box(w := 1, d := 3) = 1010003 and f:box(d := 3, w := 2) = 2010003");

    [Test]
    public async Task Keywords_OmittingEveryOptionalParameter_TakeTheDefaults() =>
        await AssertValid("f:box(w := 4) = 4010100");

    [Test]
    public async Task Keywords_SkippedDefault_ReadsTheFocusOfTheCaller() =>
        await AssertValid(
            "f:name(w := 1, last := 'z') = 'a' and f:name(last := 'z', w := 1) = 'a'",
            "<xsl:function name=\"f:name\"><xsl:param name=\"w\"/><xsl:param name=\"n\" required=\"no\" select=\"name(.)\"/>"
                + "<xsl:param name=\"last\" required=\"no\"/><xsl:sequence select=\"$n\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_ArgumentIsConvertedByTheParameterType() =>
        await AssertValid("f:box(w := 1, d := xs:untypedAtomic('3')) = 1010003");

    [Test]
    public async Task Keywords_ReachAFunctionWithoutOptionalParameters() =>
        await AssertValid(
            "f:sub(b := 1, a := 5) = 4",
            "<xsl:function name=\"f:sub\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/><xsl:sequence select=\"$a - $b\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_InAFunctionWithTheSameNameAndAnotherArity_PickTheOneThatBinds() =>
        await AssertValid(
            "f:p(x := 1) = 'x' and f:p(y := 1, z := 2) = 'yz'",
            "<xsl:function name=\"f:p\"><xsl:param name=\"x\"/><xsl:sequence select=\"'x'\"/></xsl:function>"
                + "<xsl:function name=\"f:p\"><xsl:param name=\"y\"/><xsl:param name=\"z\"/><xsl:sequence select=\"'yz'\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_WithAQName_BindAParameterInANamespaceByExpandedName() =>
        await AssertValid(
            "f:q(a := 3, f:a := 10) = 3 and f:q(Q{urn:f}a := 10, Q{}a := 3) = 3",
            "<xsl:function name=\"f:q\"><xsl:param name=\"f:a\"/><xsl:param name=\"a\"/><xsl:sequence select=\"$a\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_OnAPrivateFunctionInNoNamespace_SkipTheOptionalOne() =>
        await AssertValid(
            "g(b := 1) = 'x1' and g(b := 1, a := 'y') = 'y1'",
            "<xsl:function name=\"g\"><xsl:param name=\"a\" required=\"no\" select=\"'x'\"/><xsl:param name=\"b\"/>"
                + "<xsl:sequence select=\"concat($a, $b)\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_NamingTheRequiredParameterAfterAnOptionalOne_TakeTheDefault() =>
        await AssertValid(
            "f:pair(b := 'B') = 'dB' and f:pair(b := 'B', a := 'A') = 'AB'",
            "<xsl:function name=\"f:pair\"><xsl:param name=\"a\" required=\"no\" select=\"'d'\"/><xsl:param name=\"b\"/>"
                + "<xsl:sequence select=\"concat($a, $b)\"/></xsl:function>"
        );

    [Test]
    public async Task Keywords_InAnArrowCall_BindByName() =>
        await AssertValid("(1 => f:box(d := 3)) = 1010003 and (2 => f:box(h := 5)) = 2005100");

    [Test]
    public async Task Keywords_OfFunctionsWithOverlappingNamesAndArities_ReachTheOneThatBinds() =>
        await AssertValid(
            "f:r(x := 'a') = 'one' and f:r(y := 'a', p := 'b') = 'two' and f:r('a') = 'one'",
            "<xsl:function name=\"f:r\"><xsl:param name=\"x\"/><xsl:sequence select=\"'one'\"/></xsl:function>"
                + "<xsl:function name=\"f:r\"><xsl:param name=\"p\"/><xsl:param name=\"y\"/><xsl:sequence select=\"'two'\"/></xsl:function>"
        );

    [Test]
    [Arguments("f:box(w := 1, x := 2)")] // unknown name
    [Arguments("f:box(1, w := 2)")] // a positional argument already supplies it
    [Arguments("f:box(h := 2)")] // the required parameter is missing
    [Arguments("f:box(h := 2, d := 3)")] // the required parameter is missing, optional ones are not enough
    [Arguments("f:box(1, 2, 3, d := 4)")] // more arguments than parameters
    public async Task Keywords_InvalidCall_IsAStaticErrorNoFunctionMatches(string call)
    {
        var failure = BuildFailure(Principal(Volume, $"exists({call})"));
        var text = string.Join("|", failure.Issues.Select(i => i.Message));

        await Assert.That(text).Contains("No function matches").Because(text);
    }

    [Test]
    [Arguments("f:box(w := 1, w := 2)")] // the same name twice
    [Arguments("f:box(f:w := 1)")] // a prefixed name is no parameter name
    public async Task Keywords_RejectedByTheGrammar_FailTheBuild(string call) =>
        await Assert.That(BuildFailure(Principal(Volume, $"exists({call})")).Issues.Count).IsGreaterThan(0);

    [Test]
    public async Task Keywords_WithAPlaceholder_IsAStaticError()
    {
        var failure = BuildFailure(Principal(Volume, "exists(f:box(w := 1, h := ?))"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Keywords_UnderXslt3_StayASyntaxError() =>
        await Assert
            .That(BuildFailure(Principal(Volume, "f:box(w := 1) = 1010100", "xslt3")).Issues.Count)
            .IsGreaterThan(0);
}
