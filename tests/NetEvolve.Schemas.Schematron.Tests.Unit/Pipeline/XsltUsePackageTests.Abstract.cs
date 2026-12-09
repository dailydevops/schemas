namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;

/// <summary>Abstract components of a used package (#2344): the using package overrides every one of them (XTSE3040).</summary>
public partial class XsltUsePackageTests
{
    private static string AbstractFn(string name) =>
        $"<xsl:function name=\"f:{name}\" visibility=\"abstract\"><xsl:param name=\"x\"/></xsl:function>";

    private static readonly (string, string, string) AbstractLib = (
        Lib,
        "1.0",
        AbstractFn("hook") + Fn("pub", "public", "f:hook($x) + 1")
    );

    private static async Task AssertFails(SchemaCompilationException failure, string part) =>
        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains(part, StringComparison.Ordinal)))
            .IsTrue()
            .Because(string.Join("|", failure.Issues.Select(i => i.Message)));

    [Test]
    public async Task AbstractFunction_OverriddenByTheUse_IsCalledByThePackage() =>
        await AssertPasses(Build("f:pub(2) = 5", Use(Lib, "*", Override(Fn("hook", "public", "$x * 2"))), AbstractLib));

    [Test]
    public async Task AbstractNamedTemplate_OverriddenByTheUse_IsCalledByThePackage() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'O'",
                Use(Lib, "*", Override("<xsl:template name=\"f:tpl\">O</xsl:template>"))
                    + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"abstract\"/>")
            )
        );

    [Test]
    public async Task AbstractFunction_NotOverridden_IsXTSE3040() =>
        await AssertFails(Fail("true()", Use(Lib), AbstractLib), "XTSE3040");

    [Test]
    public async Task AbstractFunction_OverriddenWithAnotherArity_IsXTSE3040() =>
        await AssertFails(
            Fail(
                "true()",
                Use(
                    Lib,
                    "*",
                    Override(
                        "<xsl:function name=\"f:hook\"><xsl:param name=\"x\"/><xsl:param name=\"y\"/><xsl:sequence select=\"1\"/></xsl:function>"
                    )
                ),
                AbstractLib
            ),
            "XTSE3040"
        );

    [Test]
    public async Task OneOfTwoAbstractFunctionsOverridden_IsXTSE3040() =>
        await AssertFails(
            Fail(
                "true()",
                Use(Lib, "*", Override(Fn("a", "public", "1"))),
                (Lib, "1.0", AbstractFn("a") + AbstractFn("b"))
            ),
            "XTSE3040"
        );

    [Test]
    public async Task AbstractFunctionWithABody_IsAnError() =>
        await AssertFails(Fail("true()", Use(Lib), (Lib, "1.0", Fn("hook", "abstract", "1"))), "abstract");

    [Test]
    public async Task AbstractFunction_HiddenByAccept_IsXTSE3040() =>
        await AssertFails(
            Fail(
                "true()",
                Use(Lib, "*", "<xsl:accept component=\"*\" names=\"f:hook\" visibility=\"hidden\"/>"),
                AbstractLib
            ),
            "XTSE3040"
        );

    private const string AcceptHookAbstract =
        "<xsl:accept component=\"function\" names=\"f:hook\" visibility=\"abstract\"/>";

    [Test]
    public async Task AcceptAbstract_OfAnAbstractFunction_StillNeedsTheOverride() =>
        await AssertPasses(
            Build(
                "f:pub(2) = 5",
                Use(Lib, "*", AcceptHookAbstract + Override(Fn("hook", "public", "$x * 2"))),
                AbstractLib
            )
        );

    [Test]
    public async Task AcceptAbstract_OfAnAbstractFunction_NotOverridden_IsXTSE3040() =>
        await AssertFails(Fail("true()", Use(Lib, "*", AcceptHookAbstract), AbstractLib), "XTSE3040");

    private const string Mid = "urn:pkg:mid";

    private const string ExposeHookAbstract =
        "<xsl:expose component=\"function\" names=\"f:hook#1\" visibility=\"abstract\"/>";

    private static (string, string, string) MidPackage(string expose) =>
        (Mid, "1.0", Use(Lib) + Fn("mid", "public", "f:pub($x)") + expose);

    [Test]
    public async Task ReExportedAbstract_OverriddenByTheOuterUse_IsCalledByTheInnerPackage() =>
        await AssertPasses(
            Build(
                "f:mid(2) = 5",
                Use(Mid, "*", Override(Fn("hook", "public", "$x * 2"))),
                AbstractLib,
                MidPackage(ExposeHookAbstract)
            )
        );

    [Test]
    public async Task ReExportedAbstract_NotOverriddenByTheOuterUse_IsXTSE3040() =>
        await AssertFails(Fail("true()", Use(Mid), AbstractLib, MidPackage(ExposeHookAbstract)), "XTSE3040");

    [Test]
    public async Task AbstractAcceptedByAPackage_NeitherOverriddenNorExposed_IsXTSE3040() =>
        await AssertFails(Fail("true()", Use(Mid), AbstractLib, MidPackage(string.Empty)), "XTSE3040");
}
