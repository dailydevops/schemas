namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;

/// <summary>Global variables and parameters of a used package (#2344): visibility, accept, expose, override, and abstract.</summary>
public partial class XsltUsePackageTests
{
    private const string Other = "urn:pkg:other";
    private const string HideAll = "<xsl:accept component=\"*\" names=\"*\" visibility=\"hidden\"/>";

    private static string Var(string name, string visibility, string select) =>
        $"<xsl:variable name=\"{name}\" visibility=\"{visibility}\" select=\"{select}\"/>";

    private static string Read(string name, string visibility, string variable) =>
        Fn(name, visibility, $"${variable} + $x");

    private static string AcceptVar(string names, string visibility) =>
        $"<xsl:accept component=\"variable\" names=\"{names}\" visibility=\"{visibility}\"/>";

    private static string ExposeVar(string names, string visibility) =>
        $"<xsl:expose component=\"variable\" names=\"{names}\" visibility=\"{visibility}\"/>";

    private static readonly (string, string, string) VarLib = (
        Lib,
        "1.0",
        Var("v", "public", "20") + Var("w", "private", "$v * 2") + Read("pub", "public", "w")
    );

    private static readonly (string, string, string) AbstractVarLib = (
        Lib,
        "1.0",
        "<xsl:variable name=\"v\" visibility=\"abstract\"/>" + Read("pub", "public", "v")
    );

    [Test]
    public async Task PublicVariable_IsReadableFromTheUsingModule() =>
        await AssertPasses(Build("$v = 20", Use(Lib), VarLib));

    [Test]
    public async Task FinalVariable_IsReadableFromTheUsingModule() =>
        await AssertPasses(Build("$v = 3", Use(Lib), (Lib, "1.0", Var("v", "final", "3"))));

    [Test]
    public async Task PrivateVariable_IsReadByThePackage() =>
        await AssertPasses(Build("f:pub(2) = 42", Use(Lib), VarLib));

    [Test]
    public async Task PrivateVariable_IsNotReadableFromTheUsingModule() =>
        await Assert.That(Fail("$w = 40", Use(Lib), VarLib).Issues.Count).IsGreaterThan(0);

    [Test]
    public async Task PublicParameter_IsReadableFromTheUsingModule() =>
        await AssertPasses(
            Build("$p = 3", Use(Lib), (Lib, "1.0", "<xsl:param name=\"p\" select=\"3\" visibility=\"public\"/>"))
        );

    [Test]
    public async Task EqualNamesInThePrincipalModuleAndThePackage_DoNotClash() =>
        await AssertPasses(
            Build(
                "$v = 1 and f:pub(0) = 2",
                "<xsl:variable name=\"v\" select=\"1\"/>" + Use(Lib),
                (Lib, "1.0", Var("v", "private", "2") + Read("pub", "public", "v"))
            )
        );

    [Test]
    public async Task PackageVariable_DoesNotSeeAVariableOfThePrincipalModule() =>
        await Assert
            .That(
                Fail(
                    "true()",
                    "<xsl:variable name=\"p\" select=\"1\"/>" + Use(Lib),
                    (Lib, "1.0", Var("v", "public", "$p"))
                ).Issues.Count
            )
            .IsGreaterThan(0);

    [Test]
    public async Task PackageFunction_DoesNotSeeAVariableOfThePrincipalModule() =>
        await Assert
            .That(
                Fail(
                    "true()",
                    "<xsl:variable name=\"p\" select=\"1\"/>" + Use(Lib),
                    (Lib, "1.0", Read("pub", "public", "p"))
                ).Issues.Count
            )
            .IsGreaterThan(0);

    [Test]
    public async Task VariableDeclaredAfterItsReader_IsFound() =>
        await AssertPasses(
            Build("$a = 8", Use(Lib), (Lib, "1.0", Var("a", "public", "$b * 2") + Var("b", "private", "4")))
        );

    [Test]
    public async Task VariableWithContent_IsReadableFromTheUsingModule() =>
        await AssertPasses(
            Build(
                "$v = 21",
                Use(Lib),
                (
                    Lib,
                    "1.0",
                    "<xsl:variable name=\"v\" visibility=\"public\"><xsl:sequence select=\"21\"/></xsl:variable>"
                )
            )
        );

    [Test]
    public async Task AcceptHidden_HidesAVariable() =>
        await Assert
            .That(Fail("$v = 20", Use(Lib, "*", AcceptVar("v", "hidden")), VarLib).Issues.Count)
            .IsGreaterThan(0);

    [Test]
    public async Task AcceptPrivate_KeepsAVariableUsableByTheUsingModule() =>
        await AssertPasses(Build("$v = 20", Use(Lib, "*", AcceptVar("v", "private")), VarLib));

    [Test]
    public async Task AcceptPrivate_DoesNotReExportAVariable() =>
        await Assert
            .That(
                Fail(
                    "$v = 20",
                    Use(Mid),
                    VarLib,
                    (Mid, "1.0", Use(Lib, "*", AcceptVar("v", "private")) + ExposeVar("v", "public"))
                ).Issues.Count
            )
            .IsGreaterThan(0);

    [Test]
    public async Task AcceptHidden_OfAVariable_StillLetsThePackageReadIt() =>
        await AssertPasses(Build("f:pub(2) = 42", Use(Lib, "*", AcceptVar("v", "hidden")), VarLib));

    [Test]
    public async Task AcceptThatRaisesAVariable_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib, "*", AcceptVar("v", "final") + AcceptVar("v", "public")), VarLib),
            "less visible"
        );

    [Test]
    public async Task AcceptOfAnUnknownVariable_IsAnError() =>
        await AssertFails(Fail("true()", Use(Lib, "*", AcceptVar("zz", "hidden")), VarLib), "zz");

    [Test]
    public async Task ExposeOfAPrivateVariable_MakesItVisible() =>
        await AssertPasses(
            Build(
                "$w = 40",
                Use(Lib),
                (Lib, "1.0", Var("v", "public", "20") + Var("w", "private", "$v * 2") + ExposeVar("w", "public"))
            )
        );

    [Test]
    public async Task ExposeAsPrivate_HidesAPublicVariable() =>
        await Assert
            .That(
                Fail(
                    "$v = 20",
                    Use(Lib),
                    (Lib, "1.0", Var("v", "public", "20") + ExposeVar("v", "private"))
                ).Issues.Count
            )
            .IsGreaterThan(0);

    [Test]
    public async Task ExposeThatRaisesAFinalVariable_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib), (Lib, "1.0", Var("v", "final", "20") + ExposeVar("v", "public"))),
            "higher"
        );

    [Test]
    public async Task VariableOfAPackageThatIsReExported_IsReadableFromTheOuterModule() =>
        await AssertPasses(Build("$v = 20", Use(Mid), VarLib, (Mid, "1.0", Use(Lib) + ExposeVar("v", "public"))));

    [Test]
    public async Task VariableOfAPackageThatIsNotReExported_IsHiddenFromTheOuterModule() =>
        await Assert
            .That(Fail("$v = 20", Use(Mid), VarLib, (Mid, "1.0", Use(Lib) + Fn("mid", "public", "$v"))).Issues.Count)
            .IsGreaterThan(0);

    [Test]
    public async Task EqualVariableNamesInTwoPackages_AreAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib) + Use(Other), VarLib, (Other, "1.0", Var("v", "public", "99"))),
            "two packages"
        );

    [Test]
    public async Task EqualVariableNamesInTwoPackages_AreFineWhenOneIsHidden() =>
        await AssertPasses(
            Build("$v = 20", Use(Lib) + Use(Other, "*", HideAll), VarLib, (Other, "1.0", Var("v", "public", "99")))
        );

    [Test]
    public async Task EqualPrivateVariableNamesInTwoPackages_DoNotClash() =>
        await AssertPasses(
            Build(
                "f:a(0) = 1 and f:b(0) = 2",
                Use(Lib) + Use(Other),
                (Lib, "1.0", Var("v", "private", "1") + Read("a", "public", "v")),
                (Other, "1.0", Var("v", "private", "2") + Read("b", "public", "v"))
            )
        );

    [Test]
    public async Task OverrideOfAPublicVariable_ReplacesItForThePackageToo() =>
        await AssertPasses(Build("$v = 7 and f:pub(0) = 14", Use(Lib, "*", Override(Var("v", "public", "7"))), VarLib));

    [Test]
    public async Task OverrideOfAParameter_ReplacesIt() =>
        await AssertPasses(
            Build(
                "$p = 5",
                Use(Lib, "*", Override("<xsl:param name=\"p\" select=\"5\"/>")),
                (Lib, "1.0", "<xsl:param name=\"p\" select=\"3\" visibility=\"public\"/>")
            )
        );

    [Test]
    public async Task OverrideOfAFinalVariable_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib, "*", Override(Var("v", "public", "1"))), (Lib, "1.0", Var("v", "final", "3"))),
            "final"
        );

    [Test]
    public async Task OverrideOfAPrivateVariable_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib, "*", Override(Var("w", "public", "1"))), VarLib),
            "matches no component"
        );

    [Test]
    public async Task OverrideOfAnUnknownVariable_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib, "*", Override(Var("zz", "public", "1"))), VarLib),
            "matches no component"
        );

    [Test]
    public async Task VariableOverriddenTwice_IsAnError() =>
        await AssertFails(
            Fail(
                "true()",
                Use(Lib, "*", Override(Var("v", "public", "1")) + Override(Var("v", "public", "2"))),
                VarLib
            ),
            "more than once"
        );

    [Test]
    public async Task OverrideWithAVariable_DoesNotMatchAFunctionOfTheSameName() =>
        await AssertFails(
            Fail("true()", Use(Lib, "*", Override(Var("pub", "public", "1"))), VarLib),
            "matches no component"
        );

    [Test]
    public async Task OverridingVariable_ReadsThePackageView() =>
        await AssertPasses(
            Build(
                "$v = 30",
                Use(Lib, "*", Override(Var("v", "public", "$w * 10"))),
                (Lib, "1.0", Var("v", "public", "20") + Var("w", "private", "3"))
            )
        );

    [Test]
    public async Task AbstractVariable_OverriddenByTheUse_IsReadByThePackage() =>
        await AssertPasses(
            Build("f:pub(1) = 6 and $v = 5", Use(Lib, "*", Override(Var("v", "public", "5"))), AbstractVarLib)
        );

    [Test]
    public async Task AbstractVariable_NotOverridden_IsXTSE3040() =>
        await AssertFails(Fail("true()", Use(Lib), AbstractVarLib), "XTSE3040");

    [Test]
    public async Task AbstractVariableWithAValue_IsAnError() =>
        await AssertFails(
            Fail("true()", Use(Lib), (Lib, "1.0", "<xsl:variable name=\"v\" visibility=\"abstract\" select=\"1\"/>")),
            "abstract"
        );

    [Test]
    public async Task ReExportedAbstractVariable_OverriddenByTheOuterUse_IsReadByTheInnerPackage() =>
        await AssertPasses(
            Build(
                "f:mid(1) = 6",
                Use(Mid, "*", Override(Var("v", "public", "5"))),
                AbstractVarLib,
                (Mid, "1.0", Use(Lib) + ExposeVar("v", "abstract") + Fn("mid", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task RequiredParameterInAPackage_IsUnsupported()
    {
        var failure = Fail(
            "true()",
            Use(Lib),
            (Lib, "1.0", "<xsl:param name=\"p\" required=\"yes\" visibility=\"public\"/>")
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }
}
