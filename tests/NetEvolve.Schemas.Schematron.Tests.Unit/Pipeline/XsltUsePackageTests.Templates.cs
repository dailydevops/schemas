namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;

/// <summary>
/// A matching <c>xsl:template</c> and an <c>xsl:mode</c> in a used package are package-local (XSLT 3.0): <c>xsl:apply-templates</c> in a
/// component of the package chooses among the templates of the package only, and the stylesheet among its own, so a mode of the same name
/// in both is two modes (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    // A public function that applies templates to its argument, in a mode, and gives the string of the result.
    private static string Apply(string name, string mode = "") =>
        $"<xsl:function name=\"f:{name}\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"r\"><xsl:apply-templates select=\"$x\"{mode}/></xsl:variable><xsl:sequence select=\"string($r)\"/></xsl:function>";

    private static string Text(string value, string match = "a", string mode = "") =>
        $"<xsl:template match=\"{match}\"{mode}><xsl:text>{value}</xsl:text></xsl:template>";

    [Test]
    public async Task MatchTemplate_OfAPackage_IsAppliedByAFunctionOfThePackage() =>
        await AssertPasses(Build("f:pub(.) = 'P'", Use(Lib), (Lib, "1.0", Text("P") + Apply("pub"))));

    [Test]
    public async Task MatchTemplate_OfAPackage_IsNotAppliedByThePrincipal() =>
        await AssertPasses(Build("f:own(.) = ''", Use(Lib) + Apply("own"), (Lib, "1.0", Text("P") + Apply("pub"))));

    [Test]
    public async Task MatchTemplate_OfThePrincipal_IsNotAppliedByAFunctionOfThePackage() =>
        await AssertPasses(
            Build("f:pub(.) = '' and f:own(.) = 'M'", Use(Lib) + Text("M") + Apply("own"), (Lib, "1.0", Apply("pub")))
        );

    [Test]
    public async Task MatchTemplates_InThePackageAndThePrincipal_DoNotMeet() =>
        await AssertPasses(
            Build(
                "f:pub(.) = 'P' and f:own(.) = 'M'",
                Use(Lib) + Text("M") + Apply("own"),
                (Lib, "1.0", Text("P") + Apply("pub"))
            )
        );

    [Test]
    public async Task Mode_OfAPackage_AppliesItsOwnDeclaration() =>
        await AssertPasses(
            Build(
                "count(f:pub(.)) = 1",
                Use(Lib),
                (
                    Lib,
                    "1.0",
                    "<xsl:mode name=\"m\" on-no-match=\"deep-copy\"/>"
                        + "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"r\"><xsl:apply-templates select=\"$x\" mode=\"m\"/></xsl:variable><xsl:sequence select=\"$r/a\"/></xsl:function>"
                )
            )
        );

    [Test]
    public async Task ModesOfTheSameName_InThePackageAndThePrincipal_DoNotMeet() =>
        await AssertPasses(
            Build(
                "count(f:pub(.)) = 1",
                Use(Lib) + "<xsl:mode name=\"m\" on-no-match=\"fail\"/>",
                (
                    Lib,
                    "1.0",
                    "<xsl:mode name=\"m\" on-no-match=\"deep-copy\"/>"
                        + "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"r\"><xsl:apply-templates select=\"$x\" mode=\"m\"/></xsl:variable><xsl:sequence select=\"$r/a\"/></xsl:function>"
                )
            )
        );

    [Test]
    public async Task MatchTemplate_OfAPackage_InAMode_IsAppliedInThatMode() =>
        await AssertPasses(
            Build(
                "f:pub(.) = 'P'",
                Use(Lib),
                (Lib, "1.0", Text("P", mode: " mode=\"m\"") + Apply("pub", " mode=\"m\""))
            )
        );

    private const string Both = "<xsl:template name=\"f:tpl\" match=\"a\" visibility=\"public\">P</xsl:template>";

    [Test]
    public async Task NamedMatchTemplate_OfAPackage_IsCallableByNameFromThePrincipal() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'P'",
                Use(Lib) + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (Lib, "1.0", Both)
            )
        );

    [Test]
    public async Task NamedMatchTemplate_OfAPackage_IsAppliedByAFunctionOfThePackageOnly() =>
        await AssertPasses(
            Build("f:pub(.) = 'P' and f:own(.) = ''", Use(Lib) + Apply("own"), (Lib, "1.0", Both + Apply("pub")))
        );
}
