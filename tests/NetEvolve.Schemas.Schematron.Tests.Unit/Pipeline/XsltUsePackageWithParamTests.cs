namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:with-param</c> in <c>xsl:use-package</c> and private stylesheet parameters under <c>xslt4</c> (#2900, XSLT 4.0 draft
/// section "Supplying Package Parameters"): a value replaces the default of a non-static parameter of the used package, and a
/// parameter can no longer be overridden or accepted by name.
/// </summary>
public class XsltUsePackageWithParamTests
{
    private const string Xsl =
        "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";
    private const string Lib = "urn:pkg:lib";

    private static string Principal(string binding, string body, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + body
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static string Package(string body) =>
        $"<xsl:package name=\"{Lib}\" package-version=\"1.0\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{body}</xsl:package>";

    // The package reads its parameter through a public function.
    private const string ReadP =
        "<xsl:function name=\"f:p\" visibility=\"public\"><xsl:sequence select=\"$p\"/></xsl:function>";

    private static string Param(string attributes = "select=\"1\"") => $"<xsl:param name=\"p\" {attributes}/>" + ReadP;

    private static string Use(string children) => $"<xsl:use-package name=\"{Lib}\">{children}</xsl:use-package>";

    private static string With(string name, string attributes) => $"<xsl:with-param name=\"{name}\" {attributes}/>";

    private sealed class Packages : IXsltPackageResolver
    {
        public IReadOnlyList<XsltPackageCandidate> GetCandidates(string packageName, CancellationToken token) =>
            packageName == Lib ? [new XsltPackageCandidate("1.0", "lib.xsl")] : [];
    }

    private static SchematronValidatorBuilder Builder(string binding, string package, string use, string test)
    {
        var files = new InMemoryResourceResolver();
        _ = files.Add("file:///lib.xsl", Encoding.UTF8.GetBytes(Package(package)));
        return PipelineFixture
            .Builder(Principal(binding, use, test))
            .WithResolver(files)
            .WithPackageResolver(new Packages());
    }

    private static async Task AssertPasses(
        string package,
        string use,
        string test,
        string binding = "xslt4",
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null
    )
    {
        var builder = Builder(binding, package, use, test);
        var validator = (configure?.Invoke(builder) ?? builder).BuildNow();
        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task AssertFails(
        string package,
        string use,
        string expected,
        string binding = "xslt4",
        string test = "true()",
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null
    )
    {
        var builder = Builder(binding, package, use, test);
        var failure = Capture(() => _ = (configure?.Invoke(builder) ?? builder).BuildNow());
        var messages = string.Join("|", failure.Issues.Select(i => i.Message));

        await Assert.That(messages).Contains(expected);
    }

    // A problem that the build finds or that the run reports.
    private static async Task AssertRejected(
        string package,
        string use,
        string test,
        string expected,
        Func<SchematronValidatorBuilder, SchematronValidatorBuilder>? configure = null
    )
    {
        var builder = Builder("xslt4", package, use, test);
        var messages = string.Empty;
        try
        {
            var validator = (configure?.Invoke(builder) ?? builder).BuildNow();
            messages = string.Join("|", Validate(validator, "<a/>").Issues.Select(i => i.Message));
        }
        catch (SchemaCompilationException failure)
        {
            messages = string.Join("|", failure.Issues.Select(i => i.Message));
        }

        await Assert.That(messages).Contains(expected);
    }

    [Test]
    public async Task WithParam_SuppliesTheValue_UnderXslt4() =>
        await AssertPasses(Param(), Use(With("p", "select=\"5\"")), "f:p() = 5");

    [Test]
    public async Task ParameterWithoutAWithParam_KeepsItsDefault() =>
        await AssertPasses(Param(), Use(string.Empty), "f:p() = 1");

    [Test]
    public async Task WithParam_IsRejectedUnderXslt3_AndNamesTheElement() =>
        await AssertFails(
            Param(),
            Use(With("p", "select=\"5\"")),
            "may only have xsl:accept and xsl:override children",
            "xslt3"
        );

    [Test]
    public async Task WithParam_ValueOfTheDeclaredType_IsAccepted() =>
        await AssertPasses(
            Param("as=\"xs:integer\" select=\"1\""),
            Use(With("p", "select=\"3\"")),
            "f:p() instance of xs:integer and f:p() = 3"
        );

    [Test]
    public async Task WithParam_ValueThatDoesNotMatchTheDeclaredType_IsAnError() =>
        await AssertRejected(
            Param("as=\"xs:integer\" select=\"1\""),
            Use(With("p", "select=\"'x'\"")),
            "f:p() = 1",
            "does not match"
        );

    [Test]
    public async Task WithParam_ValueReadsAGlobalAndAFunctionOfTheUsingModule() =>
        await AssertPasses(
            Param(),
            "<xsl:variable name=\"base\" select=\"40\"/>"
                + "<xsl:function name=\"f:two\"><xsl:sequence select=\"2\"/></xsl:function>"
                + Use(With("p", "select=\"$base + f:two()\"")),
            "f:p() = 42"
        );

    [Test]
    public async Task WithParam_ForAnUndeclaredName_IsIgnored() =>
        await AssertPasses(Param(), Use(With("other", "select=\"5\"")), "f:p() = 1");

    [Test]
    public async Task WithParam_ForAPackageVariable_IsIgnored() =>
        await AssertPasses(
            "<xsl:variable name=\"p\" select=\"1\"/>" + ReadP,
            Use(With("p", "select=\"5\"")),
            "f:p() = 1"
        );

    [Test]
    public async Task WithParam_SatisfiesARequiredParameter() =>
        await AssertPasses(Param("required=\"yes\""), Use(With("p", "select=\"7\"")), "f:p() = 7");

    [Test]
    public async Task WithParam_AndAHostValue_RaiseXtse3013() =>
        await AssertFails(Param(), Use(With("p", "select=\"5\"")), "XTSE3013", configure: b =>
            b.WithParameter("p", "9")
        );

    [Test]
    public async Task HostValue_WithoutAWithParam_StillSetsThePackageParameter() =>
        await AssertPasses(Param("as=\"xs:integer\" select=\"1\""), Use(string.Empty), "f:p() = 9", configure: b =>
            b.WithParameter("p", "9")
        );

    private const string StaticParam = "<xsl:param name=\"p\" static=\"yes\" select=\"1\"/>" + ReadP;

    [Test]
    public async Task WithParam_ForAStaticParameter_SuppliesTheValue() =>
        await AssertPasses(StaticParam, Use(With("p", "select=\"5\"")), "f:p() = 5");

    [Test]
    public async Task StaticParameterWithoutAWithParam_KeepsItsDefault() =>
        await AssertPasses(StaticParam, Use(string.Empty), "f:p() = 1");

    [Test]
    public async Task WithParam_ForAStaticParameter_SelectsDeclarationsOfThePackageByUseWhen() =>
        await AssertPasses(
            "<xsl:param name=\"p\" static=\"yes\" select=\"1\"/>"
                + "<xsl:function name=\"f:w\" visibility=\"public\" use-when=\"$p = 5\"><xsl:sequence select=\"'five'\"/></xsl:function>"
                + "<xsl:function name=\"f:w\" visibility=\"public\" use-when=\"$p != 5\"><xsl:sequence select=\"'other'\"/></xsl:function>",
            Use(With("p", "select=\"5\"")),
            "f:w() = 'five'"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_ConvertsToTheDeclaredType() =>
        await AssertPasses(
            "<xsl:param name=\"p\" static=\"yes\" as=\"xs:integer\" select=\"1\"/>" + ReadP,
            Use(With("p", "select=\"3\"")),
            "f:p() instance of xs:integer and f:p() = 3"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_WithAValueOfAnotherType_IsAnError() =>
        await AssertFails(
            "<xsl:param name=\"p\" static=\"yes\" as=\"xs:integer\" select=\"1\"/>" + ReadP,
            Use(With("p", "select=\"'x'\"")),
            "p"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_ReadsAStaticVariableOfTheUsingModule() =>
        await AssertPasses(
            StaticParam,
            "<xsl:variable name=\"s\" static=\"yes\" select=\"40\"/>" + Use(With("p", "select=\"$s + 2\"")),
            "f:p() = 42"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_ReadingANonStaticGlobal_IsAnError() =>
        await AssertFails(
            StaticParam,
            "<xsl:variable name=\"v\" select=\"40\"/>" + Use(With("p", "select=\"$v\"")),
            "not defined in the static context"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_AndAHostValue_RaiseXtse3013() =>
        await AssertFails(StaticParam, Use(With("p", "select=\"5\"")), "XTSE3013", configure: b =>
            b.WithParameter("p", "9")
        );

    [Test]
    public async Task HostValue_ForAStaticParameter_WithoutAWithParam_StillWins() =>
        await AssertPasses(StaticParam, Use(string.Empty), "f:p() = '9'", configure: b => b.WithParameter("p", "9"));

    [Test]
    public async Task WithParam_ForAStaticParameter_WithContent_IsXtse3012() =>
        await AssertFails(
            StaticParam,
            Use("<xsl:with-param name=\"p\">5</xsl:with-param>"),
            "XTSE3012: The xsl:with-param 'p'"
        );

    [Test]
    public async Task WithParam_ForAStaticParameter_WithoutASelect_IsXtse3012() =>
        await AssertFails(StaticParam, Use("<xsl:with-param name=\"p\"/>"), "XTSE3012: The xsl:with-param 'p'");

    [Test]
    public async Task WithParam_WithContent_GivesTheValue() =>
        await AssertPasses(Param(), Use("<xsl:with-param name=\"p\">5</xsl:with-param>"), "f:p() = '5'");

    [Test]
    public async Task WithParam_WithASequenceConstructor_GivesTheSequence() =>
        await AssertPasses(
            Param(),
            Use("<xsl:with-param name=\"p\" as=\"xs:integer*\"><xsl:sequence select=\"(1, 2, 3)\"/></xsl:with-param>"),
            "count(f:p()) = 3 and sum(f:p()) = 6"
        );

    [Test]
    public async Task WithParam_WithAnEmptyBody_GivesTheEmptyString() =>
        await AssertPasses(Param(), Use("<xsl:with-param name=\"p\"></xsl:with-param>"), "f:p() = ''");

    [Test]
    public async Task WithParam_ListedTwice_IsAnError() =>
        await AssertFails(Param(), Use(With("p", "select=\"5\"") + With("p", "select=\"6\"")), "more than once");

    [Test]
    public async Task WithParam_WithoutAName_IsAnError() =>
        await AssertFails(Param(), Use("<xsl:with-param select=\"5\"/>"), "name");

    [Test]
    public async Task WithParam_OnAPackageUsedTwice_IsAnError() =>
        await AssertFails(Param(), Use(With("p", "select=\"5\"")) + Use(string.Empty), "exactly one xsl:use-package");

    [Test]
    public async Task Override_OfAParameter_IsAnErrorUnderXslt4() =>
        await AssertFails(
            Param() + "<xsl:variable name=\"unused\" visibility=\"public\" select=\"0\"/>",
            Use("<xsl:override><xsl:param name=\"p\" select=\"8\"/></xsl:override>"),
            "names the parameter 'p'"
        );

    [Test]
    public async Task Override_OfAParameter_StillWorksUnderXslt3() =>
        await AssertPasses(
            Param("visibility=\"public\" select=\"1\""),
            Use("<xsl:override><xsl:param name=\"p\" select=\"8\"/></xsl:override>"),
            "f:p() = 8",
            "xslt3"
        );

    [Test]
    public async Task Accept_NamingAParameter_IsAnErrorUnderXslt4() =>
        await AssertFails(
            Param(),
            Use("<xsl:accept component=\"variable\" names=\"p\" visibility=\"private\"/>"),
            "xsl:accept element is a parameter"
        );

    [Test]
    public async Task ParameterWithAVisibilityAttribute_StaysPrivateUnderXslt4() =>
        await AssertPasses(Param("visibility=\"abstract\" select=\"1\""), Use(string.Empty), "f:p() = 1");

    [Test]
    public async Task Accept_WithAWildcard_SkipsParameters() =>
        await AssertPasses(
            Param(),
            Use("<xsl:accept component=\"variable\" names=\"*\" visibility=\"private\"/>"),
            "f:p() = 1"
        );
}
