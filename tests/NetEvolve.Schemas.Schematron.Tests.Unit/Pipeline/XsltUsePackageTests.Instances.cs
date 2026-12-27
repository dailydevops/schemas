namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas;

/// <summary>
/// Per-use package instances (#2597): a use with <c>xsl:override</c> or <c>xsl:with-param</c> gets an instance of its own, so a
/// package that two other packages use, each with its own overrides, is not shared between them (the diamond).
/// </summary>
public partial class XsltUsePackageTests
{
    private const string Left = "urn:pkg:left";
    private const string Right = "urn:pkg:right";

    private static readonly (string, string, string) Bottom = (Lib, "1.0", Fn("pub", "public", "0"));

    // A middle package that uses the bottom package with an override of pub and exports one function that calls the overridden pub.
    private static (string, string, string) Middle(string name, string fn, string value) =>
        (name, "1.0", Use(Lib, "*", Override(Fn("pub", "public", value))) + Fn(fn, "public", "f:pub($x)"));

    [Test]
    public async Task Diamond_EachMiddlePackageOverridesTheSameFunctionItself() =>
        await AssertPasses(
            Build(
                "f:left(0) = 1 and f:right(0) = 2",
                Use(Left) + Use(Right),
                Bottom,
                Middle(Left, "left", "1"),
                Middle(Right, "right", "2")
            )
        );

    [Test]
    public async Task SpecializedInstance_AppliesTheExposeOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(0) = 1",
                Use(Lib, "*", Override(Fn("pub", "public", "1"))),
                (
                    Lib,
                    "1.0",
                    Fn("pub", "private", "0")
                        + "<xsl:expose component=\"function\" names=\"f:pub\" visibility=\"public\"/>"
                )
            )
        );

    private static (string, string, string) MiddleOf(string name, string fn, string overrides) =>
        (name, "1.0", Use(Lib, "*", overrides) + Fn(fn, "public", "f:pub($x)"));

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnGlobalVariables() =>
        await AssertPasses(
            Build(
                "f:left(0) = 2 and f:right(0) = 42",
                Use(Left) + Use(Right),
                (Lib, "1.0", Var("v", "public", "20") + Var("w", "private", "$v * 2") + Read("pub", "public", "w")),
                MiddleOf(Left, "left", Override(Var("v", "public", "1"))),
                MiddleOf(Right, "right", Override(Var("v", "public", "21")))
            )
        );

    [Test]
    public async Task Diamond_EachInstanceHasItsOwnModeRules() =>
        await AssertPasses(
            Build(
                "f:left(.) = 'L' and f:right(.) = 'R'",
                Use(Left) + Use(Right),
                ModeLib(),
                MiddleOf(Left, "left", Rule("L")),
                MiddleOf(Right, "right", Rule("R"))
            )
        );

    [Test]
    public async Task Diamond_AnOverrideInOneInstance_LeavesAPlainUseOfThePackageAlone() =>
        await AssertPasses(
            Build(
                "f:left(0) = 1 and f:right(0) = 0",
                Use(Left) + Use(Right),
                Bottom,
                MiddleOf(Left, "left", Override(Fn("pub", "public", "1"))),
                (Right, "1.0", Use(Lib) + Fn("right", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task Diamond_TheOverrideOfAReExportedComponent_DoesNotChangeASharedPackage()
    {
        // Mid re-exports the function of the bottom package: the principal overrides it in its own instance, while Other keeps using the shared one.
        const string mid = "urn:pkg:mid";
        const string user = "urn:pkg:user";
        const string expose = "<xsl:expose component=\"function\" names=\"f:pub\" visibility=\"public\"/>";

        await AssertPasses(
            Build(
                "f:pub(0) = 7 and f:user(0) = 0",
                Use(user) + Use(mid, "*", Override(Fn("pub", "public", "7"))),
                Bottom,
                (mid, "1.0", Use(Lib) + expose),
                (user, "1.0", Use(mid) + Fn("user", "public", "f:pub($x)"))
            )
        );
    }

    private const string ExposePub = "<xsl:expose component=\"function\" names=\"f:pub\" visibility=\"public\"/>";

    [Test]
    public async Task Diamond_AMiddlePackageThatReExportsItsOverride_DoesNotChangeTheOtherInstance() =>
        await AssertPasses(
            Build(
                "f:left(0) = 1 and f:right(0) = 2",
                Use(Left) + Use(Right),
                Bottom,
                (
                    Left,
                    "1.0",
                    Use(Lib, "*", Override(Fn("pub", "public", "1"))) + ExposePub + Fn("left", "public", "f:pub($x)")
                ),
                (Right, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "2"))) + Fn("right", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task ReExportedOverride_OfAPackageUsedByTheModule_IsVisible() =>
        await AssertPasses(
            Build(
                "f:pub(0) = 1",
                Use(Left),
                Bottom,
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + ExposePub)
            )
        );

    [Test]
    public async Task ReExportedOverride_UsedByTwoModules_SharesTheInstanceOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(0) = 1 and f:user(0) = 1",
                Use(Left) + Use(Right),
                Bottom,
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + ExposePub),
                (Right, "1.0", Use(Left) + Fn("user", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task ReExportedOverride_OverriddenAgainWithOriginal_ChainsToTheFirstOverride() =>
        await AssertPasses(
            Build(
                "f:pub(0) = 11",
                Use(Left, "*", Override(Fn("pub", "public", "xsl:original($x) + 10"))),
                Bottom,
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + ExposePub)
            )
        );

    [Test]
    public async Task ReExportedOverride_OverriddenAgainAndUsedByAnotherPackage_KeepsTheOtherInstance() =>
        await AssertPasses(
            Build(
                "f:pub(0) = 11 and f:user(0) = 1",
                Use(Left, "*", Override(Fn("pub", "public", "xsl:original($x) + 10"))) + Use(Right),
                Bottom,
                (Left, "1.0", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + ExposePub),
                (Right, "1.0", Use(Left) + Fn("user", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task Chain_OfPackagesThatEachUseTheNextTwiceWithAnOverride_StopsAtTheExternalResourceLimit()
    {
        const int depth = 30;
        var documents = new (string, string, string)[depth];
        for (var i = 0; i < depth; i++)
        {
            var next = $"urn:pkg:chain{i + 1}";
            documents[i] =
                i == depth - 1
                    ? ($"urn:pkg:chain{i}", "1.0", Fn("leaf", "public", "1"))
                    : (
                        $"urn:pkg:chain{i}",
                        "1.0",
                        Use(next, "*", "<xsl:override/>") + Use(next, "*", "<xsl:override/>")
                    );
        }

        var failure = Fail("true()", Use("urn:pkg:chain0", "*", "<xsl:override/>"), documents);

        await AssertFailsWith(failure, CoreDiagnosticCodes.ExternalResourceLimitExceeded);
    }
}
