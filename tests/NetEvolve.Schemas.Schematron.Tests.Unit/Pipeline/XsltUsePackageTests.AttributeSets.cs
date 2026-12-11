namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;

/// <summary>
/// An <c>xsl:attribute-set</c> of a used package is a component (XSLT 3.0 section 3.5.3, #2344): a public or final set is visible to the
/// using module through <c>use-attribute-sets</c>, a private one is not, <c>xsl:accept</c> and <c>xsl:expose</c> address it with
/// <c>component="attribute-set"</c>, and <c>xsl:override</c> replaces it as a whole (attribute sets are never merged across packages).
/// </summary>
public partial class XsltUsePackageTests
{
    private static string VisibleSet(string visibility, string value, string name = "s", string use = "") =>
        $"<xsl:attribute-set name=\"{name}\" visibility=\"{visibility}\"{use}><xsl:attribute name=\"k\">{value}</xsl:attribute></xsl:attribute-set>";

    private const string OwnFn =
        "<xsl:function name=\"f:own\"><xsl:variable name=\"e\"><e xmlns=\"\" xsl:use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"string-join($e/e/@*/string(), ',')\"/></xsl:function>";

    private static string AttributeSetExpose(string visibility) =>
        $"<xsl:expose component=\"attribute-set\" names=\"s\" visibility=\"{visibility}\"/>";

    [Test]
    [Arguments("public")]
    [Arguments("final")]
    public async Task ExportedAttributeSet_IsUsableByTheUsingModule(string visibility) =>
        await AssertPasses(Build("f:own() = 'pkg'", Use(Lib) + OwnFn, (Lib, "1.0", VisibleSet(visibility, "pkg"))));

    [Test]
    public async Task PrivateAttributeSet_StaysHiddenFromTheUsingModule()
    {
        var failure = Fail("f:own() = 'pkg'", Use(Lib) + OwnFn, (Lib, "1.0", VisibleSet("private", "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task AcceptHidden_HidesAnAttributeSet()
    {
        var accept = "<xsl:accept component=\"attribute-set\" names=\"s\" visibility=\"hidden\"/>";
        var failure = Fail("f:own() = 'pkg'", Use(Lib, "*", accept) + OwnFn, (Lib, "1.0", VisibleSet("public", "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task ExposeOfAnAttributeSet_ReExportsItFromTheUsingPackage()
    {
        var inner = ("urn:pkg:inner", "1", VisibleSet("public", "deep"));

        await AssertPasses(
            Build(
                "f:own() = 'deep'",
                Use("urn:pkg:outer") + OwnFn,
                inner,
                ("urn:pkg:outer", "1", Use("urn:pkg:inner") + AttributeSetExpose("public"))
            )
        );

        var failure = Fail(
            "f:own() = 'deep'",
            Use("urn:pkg:outer") + OwnFn,
            inner,
            ("urn:pkg:outer", "1", Use("urn:pkg:inner"))
        );
        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task ExposeOfAPrivateAttributeSet_RaisesItToPublic() =>
        await AssertPasses(
            Build(
                "f:own() = 'pkg'",
                Use(Lib) + OwnFn,
                (Lib, "1.0", VisibleSet("private", "pkg") + AttributeSetExpose("public"))
            )
        );

    [Test]
    public async Task AttributeSetOfAPackage_ResolvesItsNamesInThePackage()
    {
        // The set calls a private function and uses a private set of its package; the using module has a function and a set of the same names.
        var package =
            Fn("priv", "private", "'pkg'")
            + "<xsl:attribute-set name=\"t\"><xsl:attribute name=\"m\">x</xsl:attribute></xsl:attribute-set>"
            + "<xsl:attribute-set name=\"s\" visibility=\"public\" use-attribute-sets=\"t\"><xsl:attribute name=\"k\" select=\"f:priv(1)\"/></xsl:attribute-set>";
        var principal =
            Use(Lib)
            + Fn("priv", "public", "'own'")
            + "<xsl:attribute-set name=\"t\"><xsl:attribute name=\"m\">own</xsl:attribute></xsl:attribute-set>"
            + OwnFn;

        await AssertPasses(Build("f:own() = 'x,pkg'", principal, (Lib, "1.0", package)));
    }

    [Test]
    public async Task AttributeSetOfTheUsingModule_ClashingWithAnAcceptedOne_IsAnError()
    {
        var principal =
            Use(Lib)
            + "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"k\">own</xsl:attribute></xsl:attribute-set>"
            + OwnFn;
        var failure = Fail("f:own() = 'pkg'", principal, (Lib, "1.0", VisibleSet("public", "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.LetDuplicate);
        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3050");
    }

    [Test]
    public async Task AttributeSet_AcceptedFromTwoPackages_IsAnError()
    {
        var failure = Fail(
            "f:own() = 'a'",
            Use("urn:pkg:a") + Use("urn:pkg:b") + OwnFn,
            ("urn:pkg:a", "1", VisibleSet("public", "a")),
            ("urn:pkg:b", "1", VisibleSet("public", "b"))
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.LetDuplicate);
    }

    private const string AbstractSet = "<xsl:attribute-set name=\"s\" visibility=\"abstract\"/>";

    private const string PubFn =
        "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"e\"><e xmlns=\"\" xsl:use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"string-join($e/e/@*/string(), ',')\"/></xsl:function>";

    [Test]
    public async Task AbstractAttributeSet_OverriddenByTheUse_IsUsedByTheUsingModuleAndThePackage() =>
        await AssertPasses(
            Build(
                "f:own() = 'own' and f:pub(1) = 'own'",
                Use(Lib, "*", Override(AttributeSetOf("own"))) + OwnFn,
                (Lib, "1.0", AbstractSet + PubFn)
            )
        );

    [Test]
    public async Task AbstractAttributeSet_NotOverridden_IsXtse3040()
    {
        var failure = Fail("true()", Use(Lib), (Lib, "1.0", AbstractSet));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3040");
    }

    [Test]
    public async Task AbstractAttributeSet_ExposedAsAbstract_PassesTheDutyToTheOuterUse()
    {
        var outer = ("urn:pkg:outer", "1", Use("urn:pkg:inner") + AttributeSetExpose("abstract"));
        var inner = ("urn:pkg:inner", "1", AbstractSet);

        await AssertPasses(
            Build("f:own() = 'own'", Use("urn:pkg:outer", "*", Override(AttributeSetOf("own"))) + OwnFn, inner, outer)
        );

        var failure = Fail("true()", Use("urn:pkg:outer"), inner, outer);
        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3040");
    }

    [Test]
    [Arguments("<xsl:attribute name=\"k\">x</xsl:attribute>", "")]
    [Arguments("", " use-attribute-sets=\"t\"")]
    public async Task AbstractAttributeSet_WithAttributesOrUseAttributeSets_IsAnError(string body, string use)
    {
        var package =
            "<xsl:attribute-set name=\"t\"/>"
            + $"<xsl:attribute-set name=\"s\" visibility=\"abstract\"{use}>{body}</xsl:attribute-set>";
        var failure = Fail("true()", Use(Lib, "*", Override(AttributeSetOf("own"))), (Lib, "1.0", package));

        await Assert.That(failure.Issues.Single().Message).Contains("abstract");
    }

    [Test]
    public async Task OverrideOfAnAbstractAttributeSet_MayUseOtherSets() =>
        await AssertPasses(
            Build(
                "f:own() = 'u,own'",
                Use(
                    Lib,
                    "*",
                    Override(
                        "<xsl:attribute-set name=\"s\" use-attribute-sets=\"u\"><xsl:attribute name=\"k\">own</xsl:attribute></xsl:attribute-set>"
                    )
                ) + OwnFn,
                (
                    Lib,
                    "1.0",
                    AbstractSet
                        + "<xsl:attribute-set name=\"u\" visibility=\"public\"><xsl:attribute name=\"j\">u</xsl:attribute></xsl:attribute-set>"
                )
            )
        );

    [Test]
    public async Task OriginalInTheOverrideOfAnAbstractAttributeSet_IsXtse3075()
    {
        var principal = Use(Lib, "*", Override("<xsl:attribute-set name=\"s\" use-attribute-sets=\"xsl:original\"/>"));
        var failure = Fail("true()", principal, (Lib, "1.0", AbstractSet));

        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3075");
    }

    [Test]
    public async Task OriginalInADescendantInTheOverrideOfAnAbstractAttributeSet_IsXtse3075()
    {
        var principal = Use(
            Lib,
            "*",
            Override(
                "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"x\"><e xmlns=\"\" xsl:use-attribute-sets=\"xsl:original\"/></xsl:attribute></xsl:attribute-set>"
            )
        );
        var failure = Fail("true()", principal, (Lib, "1.0", AbstractSet));

        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3075");
    }

    [Test]
    public async Task OverriddenAttributeSet_ReplacesTheComponentAsAWhole_AlsoInsideThePackage()
    {
        var package =
            VisibleSet("public", "pkg")
            + "<xsl:attribute-set name=\"s\" visibility=\"public\"><xsl:attribute name=\"extra\">pkg</xsl:attribute></xsl:attribute-set>"
            + "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/><xsl:variable name=\"e\"><e xmlns=\"\" xsl:use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"string-join($e/e/@*/string(), ',')\"/></xsl:function>";
        var principal =
            Use(
                Lib,
                "*",
                Override(
                    "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"k\">own</xsl:attribute></xsl:attribute-set>"
                )
            ) + OwnFn;

        await AssertPasses(Build("f:own() = 'own' and f:pub(1) = 'own'", principal, (Lib, "1.0", package)));
    }

    [Test]
    public async Task OverriddenAttributeSet_OfAPackageThatDeclaredItSeveralTimes_ReplacesAllDeclarations() =>
        await AssertPasses(
            Build(
                "f:own() = 'own'",
                Use(
                    Lib,
                    "*",
                    Override(
                        "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"k\">own</xsl:attribute></xsl:attribute-set>"
                    )
                ) + OwnFn,
                (
                    Lib,
                    "1.0",
                    VisibleSet("public", "pkg")
                        + "<xsl:attribute-set name=\"s\" visibility=\"public\"><xsl:attribute name=\"j\">pkg</xsl:attribute></xsl:attribute-set>"
                )
            )
        );

    [Test]
    [Arguments("private")]
    [Arguments("final")]
    public async Task OverrideOfANonPublicAttributeSet_IsAnError(string visibility)
    {
        var principal = Use(Lib, "*", Override(AttributeSetOf("own")));
        var failure = Fail("true()", principal, (Lib, "1.0", VisibleSet(visibility, "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task OverrideOfAnUnknownAttributeSet_IsAnError()
    {
        var principal = Use(Lib, "*", Override(AttributeSetOf("own")));
        var failure = Fail("true()", principal, (Lib, "1.0", VisibleSet("public", "pkg", "other")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task AttributeSet_OverriddenTwice_IsAnError()
    {
        var principal = Use(Lib, "*", Override(AttributeSetOf("a") + AttributeSetOf("b")));
        var failure = Fail("true()", principal, (Lib, "1.0", VisibleSet("public", "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.LetDuplicate);
    }

    [Test]
    public async Task OverriddenAttributeSet_HomonymousWithADeclarationOfTheUsingModule_IsAnError()
    {
        var principal =
            Use(Lib, "*", Override(AttributeSetOf("own")))
            + "<xsl:attribute-set name=\"s\"><xsl:attribute name=\"k\">other</xsl:attribute></xsl:attribute-set>"
            + OwnFn;
        var failure = Fail("f:own() = 'own'", principal, (Lib, "1.0", VisibleSet("public", "pkg")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.LetDuplicate);
        await Assert.That(failure.Issues.Single().Message).Contains("XTSE3055");
    }

    private const string PkgSets =
        "<xsl:attribute-set name=\"s\" visibility=\"public\"><xsl:attribute name=\"j\">pkg</xsl:attribute><xsl:attribute name=\"k\">pkg</xsl:attribute></xsl:attribute-set>"
        + "<xsl:attribute-set name=\"u\" visibility=\"public\"><xsl:attribute name=\"k\">u</xsl:attribute></xsl:attribute-set>";

    private static string OriginalSet(string use, string attributes = "", string wrapper = "") =>
        Use(
            Lib,
            "*",
            Override(
                $"<xsl:attribute-set name=\"s\" use-attribute-sets=\"{use}\">{attributes}</xsl:attribute-set>" + wrapper
            )
        ) + OwnFn;

    [Test]
    [Arguments("xsl:original", "pkg,pkg")]
    [Arguments("xsl:original u", "pkg,u")]
    [Arguments("u xsl:original", "pkg,pkg")]
    public async Task OriginalInAnOverridingAttributeSet_IsTheOverriddenSetAtItsTokenPosition(
        string use,
        string expected
    ) => await AssertPasses(Build($"f:own() = '{expected}'", OriginalSet(use), (Lib, "1.0", PkgSets)));

    [Test]
    public async Task OriginalInAnOverridingAttributeSet_ComesBeforeTheOwnAttributes() =>
        await AssertPasses(
            Build(
                "f:own() = 'pkg,own'",
                OriginalSet("xsl:original", "<xsl:attribute name=\"k\">own</xsl:attribute>"),
                (Lib, "1.0", PkgSets)
            )
        );

    [Test]
    public async Task OriginalInADescendantOfAnOverridingAttributeSet_Compiles() =>
        await AssertPasses(
            Build(
                "true()",
                OriginalSet(
                    "u",
                    "<xsl:attribute name=\"x\"><e xmlns=\"\" xsl:use-attribute-sets=\"xsl:original\"/></xsl:attribute>"
                ),
                (Lib, "1.0", PkgSets)
            )
        );

    [Test]
    public async Task OriginalOutsideAnOverride_IsAnUnknownAttributeSet()
    {
        var failure = Fail(
            "true()",
            Use(Lib),
            (Lib, "1.0", "<xsl:attribute-set name=\"t\" use-attribute-sets=\"xsl:original\"/>")
        );

        await Assert.That(failure.Issues.Single().Message).Contains("no attribute set 'xsl:original'");
    }

    [Test]
    public async Task OriginalInAnOverridingFunction_IsNotAnAttributeSet()
    {
        var failure = Fail(
            "true()",
            Use(
                Lib,
                "*",
                Override(
                    "<xsl:function name=\"f:pub\"><xsl:param name=\"x\"/><e xsl:use-attribute-sets=\"xsl:original\"/></xsl:function>"
                )
            ),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Single().Message).Contains("no attribute set 'xsl:original'");
    }

    // XSLT 3.0 10.2.2: visibility must be present with the same value on every declaration that makes up one attribute set of a package.
    [Test]
    [Arguments("public", "private")]
    [Arguments("public", "final")]
    [Arguments("final", "public")]
    public async Task AttributeSetDeclaredTwiceWithDifferentVisibility_IsAnError(string first, string second)
    {
        var failure = Fail(
            "f:own() = 'pkg'",
            Use(Lib) + OwnFn,
            (Lib, "1.0", VisibleSet(first, "a") + VisibleSet(second, "b"))
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
        await Assert.That(failure.Issues.Single().Message).Contains("visibility");
    }

    [Test]
    public async Task AttributeSetDeclaredTwiceWithTheSameVisibility_IsMerged() =>
        await AssertPasses(
            Build("true()", Use(Lib) + OwnFn, (Lib, "1.0", VisibleSet("public", "a") + VisibleSet("public", "b")))
        );
}
