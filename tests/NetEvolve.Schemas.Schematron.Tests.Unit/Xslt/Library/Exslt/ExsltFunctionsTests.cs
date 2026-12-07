namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Library.Exslt;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The EXSLT Functions module (#68): <c>func:function</c> and <c>func:result</c> are aliases of <c>xsl:function</c> and <c>xsl:sequence</c> under the <c>exslt</c> binding.</summary>
public class ExsltFunctionsTests
{
    private const string Namespaces =
        " xmlns:func=\"http://exslt.org/functions\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:my=\"urn:my\"";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            $"<ns prefix=\"my\" uri=\"urn:my\"/>{declarations}<pattern><rule context=\"a\"><assert test=\"{test}\">failed</assert></rule></pattern>",
            $" queryBinding=\"{binding}\"{Namespaces}"
        );

    private const string Double =
        "<func:function name=\"my:double\"><xsl:param name=\"x\"/><func:result select=\"$x * 2\"/></func:function>";

    private const string Factorial =
        "<func:function name=\"my:fact\"><xsl:param name=\"n\"/>"
        + "<xsl:choose><xsl:when test=\"$n le 1\"><func:result select=\"1\"/></xsl:when>"
        + "<xsl:otherwise><func:result select=\"$n * my:fact($n - 1)\"/></xsl:otherwise></xsl:choose></func:function>";

    [Test]
    [Arguments(Double, "my:double(3) = 6")]
    [Arguments(Double, "my:double(my:double(2)) = 8")]
    [Arguments(Double, "my:double(count(b)) = 4")]
    [Arguments(Factorial, "my:fact(5) = 120")]
    [Arguments(
        "<func:function name=\"my:one\"><func:result select=\"1\"/></func:function>"
            + "<func:function name=\"my:two\"><func:result select=\"2\"/></func:function>",
        "my:one() + my:two() = 3"
    )]
    [Arguments(
        "<func:function name=\"my:sum\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/><func:result select=\"$a + $b\"/></func:function>",
        "my:sum(1, 2) = 3"
    )]
    public async Task FuncFunction_UnderExslt_IsCallable(string declarations, string test)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(test);
        var validator = Build(Schema("exslt", declarations, test));

        var result = Validate(validator, "<a><b/><b/></a>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task FuncFunction_WithTextAndNestedXslt_IsRewrittenThroughout()
    {
        const string declarations =
            "<func:function name=\"my:inc\"> <xsl:param name=\"x\"/> <xsl:variable name=\"y\" select=\"$x + 1\"/>"
            + "<xsl:if test=\"$y gt 0\"><func:result select=\"$y\"/></xsl:if><func:result select=\"0\"/></func:function>";
        var validator = Build(Schema("exslt", declarations, "my:inc(1) = 2"));

        var result = Validate(validator, "<a/>");

        await Assert.That(string.Join("|", result.Issues.Select(i => i.Message))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task FuncFunction_FalseTest_ReportsTheAssertion()
    {
        var validator = Build(Schema("exslt", Double, "my:double(3) = 7"));

        var result = Validate(validator, "<a/>");

        await Assert.That(result.Issues.Select(i => i.Message)).Contains("failed");
    }

    [Test]
    public async Task FuncFunction_UnderOtherBinding_IsNotAFunction()
    {
        var failure = BuildFailure(Schema("xslt", Double, "my:double(3) = 6"));

        await Assert.That(failure.Message).Contains("my:double");
    }
}
