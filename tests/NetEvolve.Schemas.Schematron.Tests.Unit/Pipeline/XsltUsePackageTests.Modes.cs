namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// A mode with <c>visibility="public"</c> in a used package: its matching templates are merged into the mode of the same name of the
/// using module, <c>xsl:accept</c> and <c>xsl:expose</c> handle <c>component="mode"</c>, and every other mode stays package-local (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    private const string InM = " mode=\"m\"";

    private static string Mode(string name, string visibility) =>
        $"<xsl:mode name=\"{name}\" visibility=\"{visibility}\"/>";

    private static (string, string, string) ModeLib(string visibility = "public", string extra = "") =>
        (Lib, "1.0", Mode("m", visibility) + Text("P", mode: InM) + Apply("pub", InM) + extra);

    [Test]
    public async Task PublicMode_OfAPackage_IsSeenByApplyTemplatesOfThePrincipal() =>
        await AssertPasses(Build("f:own(.) = 'P'", Use(Lib) + Apply("own", InM), ModeLib()));

    [Test]
    public async Task FinalMode_OfAPackage_IsSeenByApplyTemplatesOfThePrincipal() =>
        await AssertPasses(Build("f:own(.) = 'P'", Use(Lib) + Apply("own", InM), ModeLib("final")));

    [Test]
    public async Task PrivateMode_OfAPackage_IsInvisibleToThePrincipal() =>
        await AssertPasses(Build("f:own(.) = '' and f:pub(.) = 'P'", Use(Lib) + Apply("own", InM), ModeLib("private")));

    [Test]
    public async Task UndeclaredMode_OfAPackage_IsInvisibleToThePrincipal() =>
        await AssertPasses(
            Build(
                "f:own(.) = '' and f:pub(.) = 'P'",
                Use(Lib) + Apply("own", InM),
                (Lib, "1.0", Text("P", mode: InM) + Apply("pub", InM))
            )
        );

    [Test]
    public async Task PublicMode_OfAPackage_KeepsItsDeclarationForThePrincipal() =>
        await AssertPasses(
            Build(
                "count(f:own(.)) = 1",
                Use(Lib)
                    + "<xsl:function name=\"f:own\"><xsl:param name=\"x\"/><xsl:variable name=\"r\"><xsl:apply-templates select=\"$x\" mode=\"m\"/></xsl:variable><xsl:sequence select=\"$r/a\"/></xsl:function>",
                (Lib, "1.0", "<xsl:mode name=\"m\" visibility=\"public\" on-no-match=\"deep-copy\"/>")
            )
        );

    [Test]
    public async Task Accept_Hidden_HidesAPublicMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = ''",
                Use(Lib, "*", "<xsl:accept component=\"mode\" names=\"m\" visibility=\"hidden\"/>") + Apply("own", InM),
                ModeLib()
            )
        );

    [Test]
    public async Task AcceptPrivate_KeepsAPublicModeUsableInsideTheUsingModule() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'P'",
                Use(Lib, "*", "<xsl:accept component=\"mode\" names=\"m\" visibility=\"private\"/>")
                    + Apply("own", InM),
                ModeLib()
            )
        );

    [Test]
    public async Task Accept_OfAnotherMode_KeepsThePublicMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'P'",
                Use(Lib, "*", "<xsl:accept component=\"mode\" names=\"n\" visibility=\"hidden\"/>") + Apply("own", InM),
                (Lib, "1.0", Mode("n", "public") + ModeLib().Item3)
            )
        );

    [Test]
    public async Task Accept_OfAMode_ThatDoesNotExist_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", "<xsl:accept component=\"mode\" names=\"zzz\" visibility=\"hidden\"/>"),
            ModeLib()
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Expose_Public_ReexportsAnAcceptedMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'P'",
                Use("urn:pkg:outer") + Apply("own", InM),
                ModeLib(),
                (
                    "urn:pkg:outer",
                    "1.0",
                    Use(Lib) + "<xsl:expose component=\"mode\" names=\"m\" visibility=\"public\"/>"
                )
            )
        );

    [Test]
    public async Task AcceptedMode_WithoutExpose_IsNotReexported() =>
        await AssertPasses(
            Build(
                "f:own(.) = ''",
                Use("urn:pkg:outer") + Apply("own", InM),
                ModeLib(),
                ("urn:pkg:outer", "1.0", Use(Lib))
            )
        );

    [Test]
    public async Task Expose_Public_RaisesAPrivateModeOfThePackage() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'P'",
                Use(Lib) + Apply("own", InM),
                ModeLib("private", "<xsl:expose component=\"mode\" names=\"m\" visibility=\"public\"/>")
            )
        );

    [Test]
    public async Task Expose_Private_HidesAPublicMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = ''",
                Use(Lib) + Apply("own", InM),
                ModeLib("public", "<xsl:expose component=\"mode\" names=\"m\" visibility=\"private\"/>")
            )
        );

    [Test]
    public async Task Template_OfThePrincipal_BeatsTheTemplateOfThePackageInTheSameMode() =>
        await AssertPasses(
            Build("f:own(.) = 'M' and f:pub(.) = 'P'", Use(Lib) + Text("M", mode: InM) + Apply("own", InM), ModeLib())
        );

    [Test]
    public async Task Template_OfThePrincipal_BeatsAPackageTemplateOfHigherPriorityInTheSameMode() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'M'",
                Use(Lib) + Text("M", mode: InM) + Apply("own", InM),
                (
                    Lib,
                    "1.0",
                    Mode("m", "public") + "<xsl:template match=\"a\" mode=\"m\" priority=\"5\">P</xsl:template>"
                )
            )
        );

    [Test]
    public async Task Template_OfThePackage_IsUsedWhenThePrincipalDoesNotMatch() =>
        await AssertPasses(
            Build("f:own(.) = 'P'", Use(Lib) + Text("M", match: "b", mode: InM) + Apply("own", InM), ModeLib())
        );

    [Test]
    public async Task PublicMode_OfAPackage_IsNotMergedIntoTheFunctionsOfThePackage() =>
        await AssertPasses(
            Build("f:pub(.) = 'P' and f:own(.) = 'M'", Use(Lib) + Text("M", mode: InM) + Apply("own", InM), ModeLib())
        );

    [Test]
    public async Task OtherModes_OfAPackage_StayPackageLocal() =>
        await AssertPasses(
            Build(
                "f:own(.) = 'P' and f:other(.) = '' and f:pubn(.) = 'N'",
                Use(Lib) + Apply("own", InM) + Apply("other", " mode=\"n\""),
                (
                    Lib,
                    "1.0",
                    Mode("m", "public")
                        + Text("P", mode: InM)
                        + Text("N", mode: " mode=\"n\"")
                        + Apply("pubn", " mode=\"n\"")
                )
            )
        );

    [Test]
    public async Task AbstractMode_OfAPackage_IsUnsupported()
    {
        var failure = Fail("true()", Use(Lib), (Lib, "1.0", Mode("m", "abstract")));

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }

    [Test]
    public async Task PublicUnnamedMode_OfAPackage_IsUnsupported()
    {
        var failure = Fail("true()", Use(Lib), (Lib, "1.0", "<xsl:mode visibility=\"public\"/>"));

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }
}
