namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The <c>xslt3</c> binding reads its expressions as XPath 3.1 (#3097): syntax and functions of XPath 3.x, among them
/// <c>fn:function-lookup</c> over built-in, stylesheet, and package functions.
/// </summary>
public class Xslt3ExpressionVersionTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Lib = "urn:pkg:lib";
    private const string Fn = "QName('http://www.w3.org/2005/xpath-functions', 'upper-case')";

    private sealed class Packages : IXsltPackageResolver
    {
        public IReadOnlyList<XsltPackageCandidate> GetCandidates(
            string packageName,
            CancellationToken cancellationToken
        ) => [new XsltPackageCandidate("1.0", "pkg.xsl")];
    }

    private static string Schema(string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static async Task AssertValid(ISchematronValidator validator)
    {
        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static string Function(string name, string body, string attributes = "") =>
        $"<xsl:function name=\"{name}\"{attributes}><xsl:param name=\"v\"/><xsl:sequence select=\"{body}\"/></xsl:function>";

    [Test]
    [Arguments("'a' || 'b' = 'ab'")]
    [Arguments("(1, 2) ! (. + 1) = 3")]
    [Arguments("let $x := 1 return $x = 1")]
    [Arguments("map:get(map { 'k': 1 }, 'k') = 1")]
    [Arguments("[1, 2]?2 = 2")]
    [Arguments("(function($n) { $n + 1 })(1) = 2")]
    [Arguments("function-available('function-lookup', 2)")]
    [Arguments("type-available('xs:dateTimeStamp')")]
    [Arguments("function-lookup(" + Fn + ", 1)('a') = 'A'")]
    public async Task Xpath31_IsRead(string test) => await AssertValid(Build(Schema(string.Empty, test)));

    [Test]
    [Arguments("key('k', 'x')/name() = 'a'")]
    [Arguments("generate-id(/*) != ''")]
    [Arguments("format-number(1234.5, '#,##0.0') = '1,234.5'")]
    public async Task XsltHostFunctions_StayAvailable(string test) =>
        await AssertValid(Build(Schema("<xsl:key name=\"k\" match=\"a\" use=\"'x'\"/>", test)));

    [Test]
    public async Task MapType_InAsAttribute_IsRead() =>
        await AssertValid(
            Build(Schema("<xsl:variable name=\"m\" as=\"map(*)\" select=\"map { 'k': 1 }\"/>", "$m?k = 1"))
        );

    [Test]
    public async Task FunctionLookup_StylesheetFunction_IsCalled() =>
        await AssertValid(
            Build(Schema(Function("f:twice", "$v * 2"), "function-lookup(QName('urn:f', 'twice'), 1)(2) = 4"))
        );

    [Test]
    public async Task FunctionLookup_PackageFunctions_SeePublicOnlyFromOutside(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var files = new InMemoryResourceResolver();
        var library =
            Function("f:hidden", "$v * 3", " visibility=\"private\"")
            + Function("f:shown", "function-lookup(QName('urn:f', 'hidden'), 1)($v)", " visibility=\"public\"");
        _ = files.Add(
            "file:///pkg.xsl",
            Encoding.UTF8.GetBytes(
                $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{library}</xsl:package>"
            )
        );
        var schema = Schema(
            $"<xsl:use-package name=\"{Lib}\"/>",
            "function-lookup(QName('urn:f', 'shown'), 1)(2) = 6 and empty(function-lookup(QName('urn:f', 'hidden'), 1))"
        );

        await AssertValid(
            await Builder(schema).WithResolver(files).WithPackageResolver(new Packages()).BuildAsync(cancellationToken)
        );
    }
}
