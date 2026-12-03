namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The query binding <c>xslt1.1</c> (XSLT 1.1 W3C Working Draft of 24 August 2001, #71): XPath 1.0 compatibility mode plus the additions of
/// the draft that a validator needs, which are the variable content as a node set (11.2), parameters of <c>xsl:apply-imports</c>
/// (5.6 and 11.6), and namespace fixup (3.5); the constructs for output and foreign code (<c>xsl:document</c> with <c>href</c>, 16.5;
/// <c>xsl:script</c>, 14.4) are the unsupported construct error.
/// </summary>
public class Xslt11BindingTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns = "<ns prefix=\"f\" uri=\"urn:f\"/>";

    private static string Principal(string body) =>
        Wrap(Ns + body, $" queryBinding=\"xslt1.1\" {Xsl} xmlns:f=\"urn:f\"");

    private static string Rule(string expected) =>
        $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"f:run(.) = '{expected}'\">Got: <value-of select=\"f:run(.)\"/></assert></rule></pattern>";

    private const string Run =
        "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:value-of select=\"string-join($n/*/string(), '')\"/></xsl:function>";

    private static ISchematronValidator Validator(string principal, params (string Uri, string Body)[] modules)
    {
        var resolver = new InMemoryResourceResolver();
        foreach (var (uri, body) in modules)
        {
            _ = resolver.Add(
                "file:///" + uri,
                Encoding.UTF8.GetBytes($"<xsl:stylesheet version=\"1.1\" {Xsl}>{body}</xsl:stylesheet>")
            );
        }

        return Builder(principal).WithResolver(resolver).BuildNow();
    }

    [Test]
    public async Task Binding_IsResolvedAndEvaluatesInXPath10CompatibilityMode()
    {
        var validator = Validator(
            Principal(
                "<pattern id=\"p\"><rule context=\"a\"><assert test=\"b = 2\">b is not two.</assert></rule></pattern>"
            )
        );

        // XPath 1.0 compatibility mode: the node set b compares with a number by its first item.
        var result = Validate(validator, "<a><b>2</b><b>x</b></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // 11.2: variable-binding elements with content construct node sets, so a path step applies to the value.
    [Test]
    public async Task VariableContent_IsANodeSet_SoPathStepsApply()
    {
        var validator = Validator(
            Principal(
                "<pattern id=\"p\"><rule context=\"a\"><let name=\"v\" value=\"b\"/>"
                    + "<assert test=\"$v/@k = 'x'\">The variable is not a node set.</assert></rule></pattern>"
            )
        );

        var result = Validate(validator, "<a><b k=\"x\"/></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // 5.6 and 11.6: xsl:apply-imports passes parameters.
    [Test]
    public async Task ApplyImports_PassesTheWithParamValues()
    {
        var validator = Validator(
            Principal(
                "<xsl:import href=\"lib.xsl\"/>"
                    + "<xsl:template match=\"b\"><xsl:apply-imports><xsl:with-param name=\"v\" select=\"'x'\"/></xsl:apply-imports></xsl:template>"
                    + "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:variable name=\"r\"><xsl:apply-templates select=\"$n/*\"/></xsl:variable><xsl:value-of select=\"string($r)\"/></xsl:function>"
                    + Rule("lib-x")
            ),
            (
                "lib.xsl",
                "<xsl:template match=\"b\"><xsl:param name=\"v\"/>lib-<xsl:value-of select=\"$v\"/></xsl:template>"
            )
        );

        var result = Validate(validator, "<a><b/></a>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // 16.5: xsl:document with href writes a further output document; a validator has none.
    [Test]
    public async Task DocumentWithHref_IsTheUnsupportedConstructError()
    {
        var failure = BuildFailure(
            Principal(
                "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:document href=\"out.xml\"><x/></xsl:document></xsl:function>"
                    + Rule("x")
            )
        );

        var issue = failure.Issues.Single();
        await Assert.That(issue.Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(issue.Message).Contains("href", System.StringComparison.Ordinal);
    }

    [Test]
    public async Task DocumentWithoutHref_IsAnInstruction()
    {
        var validator = Validator(
            Principal(
                "<xsl:function name=\"f:run\"><xsl:param name=\"n\"/><xsl:variable name=\"d\"><xsl:document><x/></xsl:document></xsl:variable><xsl:value-of select=\"name($d/*)\"/></xsl:function>"
                    + Rule("x")
            )
        );

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    // 14.4: xsl:script defines extension functions in a foreign language.
    [Test]
    public async Task Script_IsTheUnsupportedConstructError()
    {
        var failure = BuildFailure(
            Principal(
                "<xsl:script implements-prefix=\"f\" language=\"javascript\">function run(){}</xsl:script>"
                    + Run
                    + Rule("")
            )
        );

        var issue = failure.Issues.Single();
        await Assert.That(issue.Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(issue.Message).Contains("script", System.StringComparison.Ordinal);
    }
}
