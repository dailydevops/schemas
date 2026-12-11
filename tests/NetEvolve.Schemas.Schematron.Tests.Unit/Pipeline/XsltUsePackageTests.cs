namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:use-package</c> with <c>xsl:accept</c> and <c>xsl:expose</c> (DEF-13, #25): a package is located through the
/// <see cref="IXsltPackageResolver"/> of the host, its public and final components are visible to the using module, its private
/// components are not, and every package sees its own components, so equal names in two packages do not clash.
/// </summary>
public partial class XsltUsePackageTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Principal(string body) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + body
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"$TEST$\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    private static string Package(string name, string version, string body) =>
        $"<xsl:package name=\"{name}\" package-version=\"{version}\" version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{body}</xsl:package>";

    private static string Fn(string name, string visibility, string select) =>
        $"<xsl:function name=\"f:{name}\" visibility=\"{visibility}\"><xsl:param name=\"x\"/><xsl:sequence select=\"{select}\"/></xsl:function>";

    private static string Use(string name, string version = "*", string children = "") =>
        $"<xsl:use-package name=\"{name}\" package-version=\"{version}\">{children}</xsl:use-package>";

    private sealed class Packages : IXsltPackageResolver
    {
        private readonly List<(string Name, XsltPackageCandidate Candidate)> _all = [];

        public IReadOnlyList<XsltPackageCandidate> GetCandidates(
            string packageName,
            CancellationToken cancellationToken
        ) => [.. _all.Where(entry => entry.Name == packageName).Select(entry => entry.Candidate)];

        internal void Add(string name, string version, string location) =>
            _all.Add((name, new XsltPackageCandidate(version, location)));
    }

    private static SchematronValidatorBuilder Builder(
        string test,
        string principal,
        out Packages packages,
        out InMemoryResourceResolver files,
        params (string Name, string Version, string Body)[] documents
    )
    {
        files = new InMemoryResourceResolver();
        packages = new Packages();
        for (var i = 0; i < documents.Length; i++)
        {
            var (name, version, body) = documents[i];
            var location = $"pkg{i}.xsl";
            _ = files.Add("file:///" + location, Encoding.UTF8.GetBytes(Package(name, version, body)));
            packages.Add(name, version, location);
        }

        return PipelineFixture.Builder(Principal(principal).Replace("$TEST$", test, StringComparison.Ordinal));
    }

    private static ISchematronValidator Build(
        string test,
        string principal,
        params (string Name, string Version, string Body)[] documents
    )
    {
        var builder = Builder(test, principal, out var packages, out var files, documents);
        return builder.WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    private static SchemaCompilationException Fail(
        string test,
        string principal,
        params (string Name, string Version, string Body)[] documents
    ) => Capture(() => _ = Build(test, principal, documents));

    private static async Task AssertPasses(ISchematronValidator validator)
    {
        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private const string Lib = "urn:pkg:lib";

    private static readonly (string, string, string) PublicAndPrivate = (
        Lib,
        "1.0",
        Fn("pub", "public", "f:priv($x) + 1") + Fn("priv", "private", "$x * 10")
    );

    [Test]
    public async Task PublicFunction_IsCallable_AndUsesItsOwnPrivateFunction() =>
        await AssertPasses(Build("f:pub(2) = 21", Use(Lib), PublicAndPrivate));

    [Test]
    public async Task FinalFunction_IsCallable() =>
        await AssertPasses(Build("f:fin(2) = 4", Use(Lib), (Lib, "1.0", Fn("fin", "final", "$x * 2"))));

    [Test]
    public async Task PublicNamedTemplate_IsCallableFromTheUsingModule() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'T'",
                Use(Lib) + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
            )
        );

    [Test]
    public async Task PrivateNamedTemplate_IsNotCallableFromTheUsingModule()
    {
        var failure = Fail(
            "true()",
            Use(Lib) + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
            (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"private\">T</xsl:template>")
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task FunctionWithoutAVisibilityAttribute_IsPrivate()
    {
        var failure = Fail(
            "f:pub(2) = 4",
            Use(Lib),
            (
                Lib,
                "1.0",
                Fn("pub", "public", "$x * 2").Replace(" visibility=\"public\"", string.Empty, StringComparison.Ordinal)
            )
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task PrivateFunction_IsNotCallableFromTheUsingModule()
    {
        var failure = Fail("f:priv(2) = 20", Use(Lib), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task PrivateFunctionOfAPackage_DoesNotClashWithTheSameNameInTheUsingModule() =>
        await AssertPasses(
            Build("f:pub(2) = 21 and f:priv(2) = 100", Use(Lib) + Fn("priv", "public", "$x * 50"), PublicAndPrivate)
        );

    [Test]
    public async Task PrivateFunctionsOfTwoPackages_WithOneName_DoNotClash() =>
        await AssertPasses(
            Build(
                "f:a(1) = 11 and f:b(1) = 12",
                Use("urn:pkg:a") + Use("urn:pkg:b"),
                ("urn:pkg:a", "1", Fn("a", "public", "f:h($x) + 1") + Fn("h", "private", "10")),
                ("urn:pkg:b", "1", Fn("b", "public", "f:h($x) + 1") + Fn("h", "private", "11"))
            )
        );

    [Test]
    public async Task PublicFunctionsOfTwoPackages_WithOneName_AreAnError()
    {
        var failure = Fail(
            "true()",
            Use("urn:pkg:a") + Use("urn:pkg:b"),
            ("urn:pkg:a", "1", Fn("same", "public", "1")),
            ("urn:pkg:b", "1", Fn("same", "public", "2"))
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.LetDuplicate)).IsTrue();
    }

    [Test]
    public async Task AcceptHidden_RemovesTheNamedComponent()
    {
        var accept = "<xsl:accept component=\"function\" names=\"f:pub#1\" visibility=\"hidden\"/>";
        var failure = Fail("f:pub(2) = 21", Use(Lib, "*", accept), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AcceptHiddenForOneName_KeepsTheOthers() =>
        await AssertPasses(
            Build(
                "f:two(1) = 2",
                Use(Lib, "*", "<xsl:accept component=\"function\" names=\"f:one#1\" visibility=\"hidden\"/>"),
                (Lib, "1", Fn("one", "public", "1") + Fn("two", "public", "2"))
            )
        );

    [Test]
    [Arguments("f:*")]
    [Arguments("*:one")]
    [Arguments("*")]
    public async Task AcceptWithWildcard_MatchesTheNames(string names)
    {
        var accept = $"<xsl:accept component=\"function\" names=\"{names}\" visibility=\"hidden\"/>";
        var failure = Fail("f:one(1) = 1", Use(Lib, "*", accept), (Lib, "1", Fn("one", "public", "1")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AcceptFinalForAPublicFunction_NarrowsTheVisibilityAndStaysCallable() =>
        await AssertPasses(
            Build(
                "f:one(1) = 1",
                Use(Lib, "*", "<xsl:accept component=\"*\" names=\"*\" visibility=\"final\"/>"),
                (Lib, "1", Fn("one", "public", "1"))
            )
        );

    [Test]
    public async Task AcceptPrivate_KeepsTheComponentUsableInsideTheUsingModule() =>
        await AssertPasses(
            Build(
                "f:one(1) = 1",
                Use(Lib, "*", "<xsl:accept component=\"function\" names=\"f:one#1\" visibility=\"private\"/>"),
                (Lib, "1", Fn("one", "public", "1"))
            )
        );

    [Test]
    public async Task AcceptThatRaisesTheVisibility_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", "<xsl:accept component=\"function\" names=\"f:one#1\" visibility=\"public\"/>"),
            (Lib, "1", Fn("one", "final", "1"))
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task AcceptWithAnExplicitNameThatMatchesNothing_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", "<xsl:accept component=\"function\" names=\"f:nothing#1\" visibility=\"hidden\"/>"),
            (Lib, "1", Fn("one", "public", "1"))
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task ExposeOfAPrivateComponent_MakesItPublic() =>
        await AssertPasses(
            Build(
                "f:priv(2) = 20",
                Use(Lib),
                (
                    Lib,
                    "1",
                    Fn("priv", "private", "$x * 10")
                        + "<xsl:expose component=\"function\" names=\"f:priv#1\" visibility=\"public\"/>"
                )
            )
        );

    [Test]
    public async Task ComponentOfAUsedPackage_IsNotReExportedWithoutExpose()
    {
        var inner = ("urn:pkg:inner", "1", Fn("deep", "public", "7"));
        var outer = ("urn:pkg:outer", "1", Use("urn:pkg:inner") + Fn("top", "public", "f:deep($x)"));

        await AssertPasses(Build("f:top(1) = 7", Use("urn:pkg:outer"), inner, outer));
        await Assert.That(Fail("f:deep(1) = 7", Use("urn:pkg:outer"), inner, outer).Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ExposeOfAComponentOfAUsedPackage_ReExportsIt() =>
        await AssertPasses(
            Build(
                "f:deep(1) = 7",
                Use("urn:pkg:outer"),
                ("urn:pkg:inner", "1", Fn("deep", "public", "7")),
                (
                    "urn:pkg:outer",
                    "1",
                    Use("urn:pkg:inner")
                        + "<xsl:expose component=\"function\" names=\"f:deep#1\" visibility=\"public\"/>"
                )
            )
        );

    [Test]
    public async Task PackageFunction_CannotCallAFunctionOfTheUsingModule()
    {
        var failure = Fail(
            "true()",
            Use(Lib) + Fn("mine", "public", "1"),
            (Lib, "1", Fn("peek", "public", "f:mine($x)"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task PackageCycle_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use("urn:pkg:a"),
            ("urn:pkg:a", "1", Use("urn:pkg:b")),
            ("urn:pkg:b", "1", Use("urn:pkg:a"))
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.IncludeCycle)).IsTrue();
    }

    [Test]
    [Arguments("1.2", 12)]
    [Arguments("1.*", 19)]
    [Arguments("1.2+", 20)]
    [Arguments("1.3+", 20)]
    [Arguments("1.0 to 1.2", 12)]
    [Arguments("1.1 to 1.9", 19)]
    [Arguments("1.1 to 1.*", 19)]
    [Arguments("1 to 1", 10)]
    [Arguments("to 1.1", 10)]
    [Arguments("to 1.*", 19)]
    [Arguments("to 2", 20)]
    [Arguments("2 to 3", 20)]
    [Arguments("1.3 to 1.8, 1.0 to 1.1", 10)]
    [Arguments("1+", 20)]
    [Arguments("*", 20)]
    [Arguments("1", 10)]
    [Arguments("1.0, 2.0", 20)]
    [Arguments("1.0,1.2", 12)]
    [Arguments("3.*, 1.2", 12)]
    [Arguments("1.0 , 1.*", 19)]
    public async Task VersionPattern_SelectsTheHighestMatch(string pattern, int expected) =>
        await AssertPasses(
            Build(
                $"f:v(0) = {expected}",
                Use(Lib, pattern),
                (Lib, "1.0", Fn("v", "public", "10")),
                (Lib, "1.2", Fn("v", "public", "12")),
                (Lib, "1.9", Fn("v", "public", "19")),
                (Lib, "2.0", Fn("v", "public", "20"))
            )
        );

    [Test]
    [Arguments("1.2-beta", 11)]
    [Arguments("1.2", 12)]
    [Arguments("to 1.2-beta", 11)]
    [Arguments("to 1.2", 12)]
    [Arguments("1.0 to 1.2-beta", 11)]
    [Arguments("1.2-beta to 1.2", 12)]
    [Arguments("1.2-alpha+", 13)]
    [Arguments("1.2+", 13)]
    [Arguments("1.*", 13)]
    [Arguments("1.0, 1.2-beta", 11)]
    public async Task VersionPatternWithNamePart_SelectsTheHighestMatch(string pattern, int expected) =>
        await AssertPasses(
            Build(
                $"f:v(0) = {expected}",
                Use(Lib, pattern),
                (Lib, "1.0", Fn("v", "public", "10")),
                (Lib, "1.2-beta", Fn("v", "public", "11")),
                (Lib, "1.2", Fn("v", "public", "12")),
                (Lib, "1.3-rc", Fn("v", "public", "13"))
            )
        );

    [Test]
    public async Task OmittedPackageVersion_MatchesEveryVersion() =>
        await AssertPasses(
            Build(
                "f:v(0) = 12",
                $"<xsl:use-package name=\"{Lib}\"/>",
                (Lib, "1.0", Fn("v", "public", "10")),
                (Lib, "1.2", Fn("v", "public", "12"))
            )
        );

    [Test]
    public async Task VersionPatternWithoutAMatch_IsNotFound()
    {
        var failure = Fail("true()", Use(Lib, "3.*"), (Lib, "1.0", Fn("v", "public", "10")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
        await Assert.That(failure.Issues.Single().Message).Contains(Lib);
    }

    [Test]
    [Arguments("1.2-beta.*")]
    [Arguments("1.2-be ta")]
    [Arguments("[1,2]")]
    [Arguments("1.0 to")]
    [Arguments("1.0 to 1.2+")]
    [Arguments("1.* to 2")]
    [Arguments("1.0to2.0")]
    [Arguments("1.0,")]
    [Arguments(",1.0")]
    [Arguments("1.0,1.2-beta.*")]
    [Arguments("")]
    public async Task UnsupportedVersionPattern_IsAnError(string pattern)
    {
        var failure = Fail("true()", Use(Lib, pattern), PublicAndPrivate);

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task WithoutAPackageResolver_NoPackageIsResolved()
    {
        var builder = Builder("true()", Use(Lib), out _, out var files, PublicAndPrivate);

        var failure = Capture(() => _ = builder.WithResolver(files).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
    }

    [Test]
    public async Task PackageDocument_IsDeniedByTheDefaultResolver()
    {
        var builder = Builder("true()", Use(Lib), out var packages, out _, PublicAndPrivate);

        var failure = Capture(() => _ = builder.WithPackageResolver(packages).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceDenied);
    }

    private static string Override(string body) => $"<xsl:override>{body}</xsl:override>";

    [Test]
    public async Task OverriddenPublicFunction_ReplacesTheComponent_ForTheUsingModule() =>
        await AssertPasses(Build("f:pub(2) = 7", Use(Lib, "*", Override(Fn("pub", "public", "7"))), PublicAndPrivate));

    [Test]
    public async Task OverriddenPublicFunction_IsAlsoCalledFromInsideThePackage() =>
        await AssertPasses(
            Build(
                "f:wrap(2) = 8",
                Use(Lib, "*", Override(Fn("pub", "public", "$x * 4"))),
                (Lib, "1.0", Fn("pub", "public", "$x") + Fn("wrap", "public", "f:pub($x)"))
            )
        );

    [Test]
    public async Task OverriddenNamedTemplate_ReplacesTheComponent() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'O'",
                Use(Lib, "*", Override("<xsl:template name=\"f:tpl\">O</xsl:template>"))
                    + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
            )
        );

    [Test]
    public async Task OverrideOfAFinalFunction_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override(Fn("fin", "public", "1"))),
            (Lib, "1.0", Fn("fin", "final", "$x"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OverrideOfAPrivateFunction_IsAnError()
    {
        var failure = Fail("true()", Use(Lib, "*", Override(Fn("priv", "public", "1"))), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OverrideOfAnUnknownFunction_IsAnError()
    {
        var failure = Fail("true()", Use(Lib, "*", Override(Fn("nope", "public", "1"))), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OverrideOfTheSameFunctionTwice_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override(Fn("pub", "public", "1")) + Override(Fn("pub", "public", "2"))),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OverrideWithANamedMatchTemplate_IsUnsupported()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override("<xsl:template name=\"f:tpl\" match=\"a\"/>")),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }

    [Test]
    public async Task OverrideOfAFunctionWithoutAName_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override("<xsl:function><xsl:sequence select=\"1\"/></xsl:function>")),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task OverrideOfATemplateWithoutAName_IsUnsupported()
    {
        var failure = Fail("true()", Use(Lib, "*", Override("<xsl:template>x</xsl:template>")), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OverrideOfAnUnknownTemplate_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override("<xsl:template name=\"f:none\">x</xsl:template>")),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task OverrideWithACommentChild_IgnoresTheComment() =>
        await AssertPasses(
            Build("f:pub(2) = 7", Use(Lib, "*", Override("<!-- c -->" + Fn("pub", "public", "7"))), PublicAndPrivate)
        );

    [Test]
    public async Task OverriddenPackageUsedTwice_IsAnError()
    {
        var failure = Fail("true()", Use(Lib, "*", Override(Fn("pub", "public", "1"))) + Use(Lib), PublicAndPrivate);

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }

    [Test]
    public async Task OverrideInASecondUseOfAPackage_IsAnError()
    {
        var failure = Fail("true()", Use(Lib) + Use(Lib, "*", Override(Fn("pub", "public", "1"))), PublicAndPrivate);

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsTrue();
    }

    private const string XslOriginal = "xsl:original";

    [Test]
    public async Task OriginalInAnOverriddenFunction_CallsTheOriginalBody() =>
        await AssertPasses(
            Build(
                "f:pub(2) = 21",
                Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x) + 1"))),
                (Lib, "1.0", Fn("pub", "public", "$x * 10"))
            )
        );

    [Test]
    public async Task OriginalBody_CallsAPrivateHelperOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(2) = 21",
                Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x)"))),
                (Lib, "1.0", Fn("pub", "public", "f:helper($x)") + Fn("helper", "private", "$x * 10 + 1"))
            )
        );

    [Test]
    public async Task OriginalBody_CallsTheOverrideWhenItNamesTheOverriddenFunction() =>
        await AssertPasses(
            Build(
                "f:pub(1) = 205",
                Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x) + 100"))),
                (Lib, "1.0", Fn("pub", "public", "if ($x = 0) then 5 else f:pub($x - 1)"))
            )
        );

    [Test]
    public async Task OriginalOfTwoOverriddenFunctions_ResolvesEachToItsOwnOriginal() =>
        await AssertPasses(
            Build(
                "f:a(1) = 11 and f:b(1) = 22",
                Use(
                    Lib,
                    "*",
                    Override(
                        Fn("a", "public", $"{XslOriginal}($x) + 10") + Fn("b", "public", $"{XslOriginal}($x) + 20")
                    )
                ),
                (Lib, "1.0", Fn("a", "public", "$x") + Fn("b", "public", "$x + 1"))
            )
        );

    [Test]
    public async Task OriginalInAnOverriddenTemplate_CallsTheOriginalBody() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'O+T'",
                Use(
                    Lib,
                    "*",
                    Override("<xsl:template name=\"f:tpl\">O+<xsl:call-template name=\"xsl:original\"/></xsl:template>")
                ) + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
            )
        );

    private static string TplOriginal(string with) =>
        $"<xsl:call-template name=\"xsl:original\">{with}</xsl:call-template>";

    [Test]
    public async Task OriginalTemplateCall_WithAParameterTheOriginalLacks_IsXtse0680()
    {
        var failure = Fail(
            "true()",
            Use(
                Lib,
                "*",
                Override(
                    "<xsl:template name=\"f:tpl\"><xsl:param name=\"p\"/>"
                        + TplOriginal("<xsl:with-param name=\"p\" select=\"1\"/>")
                        + "</xsl:template>"
                )
            ),
            (Lib, "1.0", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
        );

        await Assert.That(failure.Issues.Select(i => i.Constraint)).Contains("XTSE0680");
    }

    [Test]
    public async Task OriginalTemplateCall_WithAParameterTheOriginalDeclares_PassesIt() =>
        await AssertPasses(
            Build(
                "string(f:via()) = 'O+7'",
                Use(
                    Lib,
                    "*",
                    Override(
                        "<xsl:template name=\"f:tpl\">O+"
                            + TplOriginal("<xsl:with-param name=\"p\" select=\"7\"/>")
                            + "</xsl:template>"
                    )
                ) + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                (
                    Lib,
                    "1.0",
                    "<xsl:template name=\"f:tpl\" visibility=\"public\"><xsl:param name=\"p\"/><xsl:value-of select=\"$p\"/></xsl:template>"
                )
            )
        );

    [Test]
    public async Task OriginalTemplateCall_InAnOverriddenFunction_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(
                Lib,
                "*",
                Override(
                    "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/>"
                        + TplOriginal(string.Empty)
                        + "</xsl:function>"
                )
            ),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Select(i => i.Constraint)).Contains("XTSE0650");
    }

    [Test]
    public async Task OriginalFunctionCall_WithAnArityTheOriginalLacks_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x, 1)"))),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task OriginalFunctionCall_FromAFunctionThatIsNotOverridden_FailsWhenItRuns()
    {
        var validator = Build(
            "f:other(1) = 1",
            Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x)"))),
            (Lib, "1.0", Fn("pub", "public", "$x") + Fn("other", "public", $"{XslOriginal}($x)"))
        );

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task OriginalFunctionCall_WhenTheOriginalBodyFails_PropagatesTheFailure()
    {
        var validator = Build(
            "f:pub(1) = 1",
            Use(Lib, "*", Override(Fn("pub", "public", $"{XslOriginal}($x)"))),
            (Lib, "1.0", Fn("pub", "public", "$x idiv 0"))
        );

        var result = Validate(validator, "<a/>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task OriginalOutsideAnOverride_IsAnError()
    {
        var failure = Fail(
            "true()",
            "<xsl:function name=\"f:x\"><xsl:call-template name=\"xsl:original\"/></xsl:function>",
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    private static string KeyOf(string value) => $"<xsl:key name=\"k\" match=\"a\" use=\"'{value}'\"/>";

    [Test]
    public async Task KeyOfAPackage_IsUsedByTheComponentsOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(/) = 1",
                Use(Lib),
                (Lib, "1.0", KeyOf("pkg") + Fn("pub", "public", "count(key('k', 'pkg', $x))"))
            )
        );

    [Test]
    public async Task KeysOfTheSameName_InThePackageAndThePrincipal_DoNotMeet() =>
        await AssertPasses(
            Build(
                "f:pub(/) = 1 and f:own(/) = 1 and f:cross(/) = 0",
                Use(Lib)
                    + KeyOf("own")
                    + "<xsl:function name=\"f:own\"><xsl:param name=\"x\"/><xsl:sequence select=\"count(key('k', 'own', $x))\"/></xsl:function>",
                (
                    Lib,
                    "1.0",
                    KeyOf("pkg")
                        + Fn("pub", "public", "count(key('k', 'pkg', $x))")
                        + Fn("cross", "public", "count(key('k', 'own', $x))")
                )
            )
        );

    private static string AttributeSetOf(string value) =>
        $"<xsl:attribute-set name=\"s\"><xsl:attribute name=\"k\">{value}</xsl:attribute></xsl:attribute-set>";

    private const string ReadSet =
        "<xsl:variable name=\"e\"><e xmlns=\"\" xsl:use-attribute-sets=\"s\"/></xsl:variable><xsl:sequence select=\"string($e/e/@k)\"/>";

    [Test]
    public async Task AttributeSetOfAPackage_IsUsedByTheComponentsOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(1) = 'pkg'",
                Use(Lib),
                (
                    Lib,
                    "1.0",
                    AttributeSetOf("pkg")
                        + $"<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/>{ReadSet}</xsl:function>"
                )
            )
        );

    [Test]
    public async Task AttributeSetsOfTheSameName_InThePackageAndThePrincipal_DoNotMeet() =>
        await AssertPasses(
            Build(
                "f:pub(1) = 'pkg' and f:own() = 'own'",
                Use(Lib) + AttributeSetOf("own") + $"<xsl:function name=\"f:own\">{ReadSet}</xsl:function>",
                (
                    Lib,
                    "1.0",
                    AttributeSetOf("pkg")
                        + $"<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/>{ReadSet}</xsl:function>"
                )
            )
        );

    [Test]
    public async Task AttributeSetOfAPackage_IsNotVisibleToTheUsingModule()
    {
        var failure = Fail(
            "f:own() = 'pkg'",
            Use(Lib) + $"<xsl:function name=\"f:own\">{ReadSet}</xsl:function>",
            (Lib, "1.0", AttributeSetOf("pkg"))
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task AttributeSetOfAPackage_AfterTheLimitOfPlacements_IsAnError()
    {
        // 1,000 imports of a, which imports c 1,000 times: exactly the limit of placements, so the attribute set has no room left.
        var builder = Builder(
            "true()",
            string.Concat(Enumerable.Repeat("<xsl:import href=\"file:///a.xsl\"/>", 1_000)) + Use(Lib),
            out var packages,
            out var files,
            (Lib, "1.0", AttributeSetOf("pkg"))
        );
        static byte[] sheet(string body) =>
            Encoding.UTF8.GetBytes($"<xsl:stylesheet version=\"3.0\" {Xsl}>{body}</xsl:stylesheet>");
        _ = files
            .Add(
                "file:///a.xsl",
                sheet(string.Concat(Enumerable.Repeat("<xsl:import href=\"file:///c.xsl\"/>", 1_000)))
            )
            .Add("file:///c.xsl", sheet("<xsl:variable name=\"v\" select=\"1\"/>"));

        var failure = Capture(() => _ = builder.WithResolver(files).WithPackageResolver(packages).BuildNow());

        await Assert
            .That(failure.Issues.Any(i => i.Code == CoreDiagnosticCodes.ExternalResourceLimitExceeded))
            .IsTrue();
    }

    [Test]
    public async Task PackageDocument_IsNotAStylesheetModule()
    {
        var builder = Builder("true()", "<xsl:include href=\"pkg0.xsl\"/>", out _, out var files, PublicAndPrivate);

        var failure = Capture(() => _ = builder.WithResolver(files).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("Q{urn:f}one#1")]
    [Arguments("f:one one#1 f:two#1")]
    public async Task AcceptWithExpandedNameOrSeveralTokens_MatchesTheNames(string names)
    {
        var accept = $"<xsl:accept component=\"function\" names=\"{names}\" visibility=\"hidden\"/>";
        var failure = Fail(
            "f:one(1) = 1",
            Use(Lib, "*", accept),
            (Lib, "1", Fn("one", "public", "1") + Fn("two", "public", "2"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AcceptOfATemplateByName_HidesIt()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", "<xsl:accept component=\"template\" names=\"f:tpl\" visibility=\"hidden\"/>")
                + "<xsl:function name=\"f:via\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
            (Lib, "1", "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>")
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    [Arguments("<xsl:accept component=\"function\" names=\"f:one#x\" visibility=\"hidden\"/>")]
    [Arguments("<xsl:accept component=\"function\" names=\"zz:*\" visibility=\"hidden\"/>")]
    [Arguments("<xsl:accept component=\"function\" names=\"\" visibility=\"hidden\"/>")]
    [Arguments("<xsl:accept component=\"bogus\" names=\"*\" visibility=\"hidden\"/>")]
    [Arguments("<xsl:accept component=\"*\" names=\"*\" visibility=\"bogus\"/>")]
    [Arguments("<xsl:accept component=\"*\" names=\"*\"/>")]
    [Arguments("<xsl:accept component=\"*\" names=\"*\" visibility=\"hidden\"/><xsl:variable name=\"v\"/>")]
    public async Task InvalidAccept_IsAnError(string accept)
    {
        var failure = Fail("true()", Use(Lib, "*", accept), PublicAndPrivate);

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AcceptAbstract_OfAPublicComponent_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", "<xsl:accept component=\"*\" names=\"*\" visibility=\"abstract\"/>"),
            PublicAndPrivate
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task UsePackageWithoutAName_IsAnError()
    {
        var failure = Capture(() =>
            _ = Builder("true()", "<xsl:use-package/>", out var packages, out var files, PublicAndPrivate)
                .WithResolver(files)
                .WithPackageResolver(packages)
                .BuildNow()
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);
    }

    [Test]
    public async Task ExposeThatRaisesAFinalComponent_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib),
            (
                Lib,
                "1",
                Fn("one", "final", "1") + "<xsl:expose component=\"function\" names=\"f:one#1\" visibility=\"public\"/>"
            )
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    [Arguments("<xsl:expose component=\"function\" names=\"f:nothing#1\" visibility=\"public\"/>")]
    [Arguments("<xsl:expose component=\"function\" names=\"*\" visibility=\"hidden\"/>")]
    [Arguments("<xsl:expose component=\"function\" names=\"*\"/>")]
    public async Task InvalidExpose_IsAnError(string expose)
    {
        var failure = Fail("true()", Use(Lib), (Lib, "1", Fn("one", "public", "1") + expose));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task ExposeAbstract_OfAPublicComponent_IsAnError()
    {
        var failure = Fail(
            "true()",
            Use(Lib),
            (
                Lib,
                "1",
                Fn("one", "public", "1")
                    + "<xsl:expose component=\"function\" names=\"f:one#1\" visibility=\"abstract\"/>"
            )
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task CharacterMapInAPackage_IsAccepted() =>
        await Assert
            .That(
                Build(
                    "f:one(1) = 1",
                    Use(Lib),
                    (
                        Lib,
                        "1",
                        "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"b\"/></xsl:character-map>"
                            + Fn("one", "public", "1")
                    )
                )
            )
            .IsNotNull();

    [Test]
    public async Task OutputDeclarationInAPackage_IsAccepted() =>
        await Assert
            .That(
                Build("f:one(1) = 1", Use(Lib), (Lib, "1", "<xsl:output method=\"xml\"/>" + Fn("one", "public", "1")))
            )
            .IsNotNull();

    [Test]
    public async Task OutputDeclarationsInAPackage_BeyondThePlacementLimit_AreRefused()
    {
        var outputs = string.Concat(Enumerable.Repeat("<xsl:output/>", 1_000_001));

        var failure = Fail("true()", Use(Lib), (Lib, "1", outputs));

        await Assert
            .That(failure.Issues.Any(i => i.Code == CoreDiagnosticCodes.ExternalResourceLimitExceeded))
            .IsTrue();
    }

    [Test]
    public async Task OverrideOfANamedMatchTemplate_IsUnsupported()
    {
        var failure = Fail(
            "true()",
            Use(Lib, "*", Override("<xsl:template name=\"t\" match=\"a\"/>")),
            (Lib, "1", "<xsl:template name=\"t\" visibility=\"public\"/>")
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task InvalidVisibilityOfAComponent_IsAnError()
    {
        var failure = Fail("true()", Use(Lib), (Lib, "1", Fn("one", "hidden", "1")));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task UnknownChildOfUsePackage_IsMisplaced()
    {
        var failure = Fail("true()", Use(Lib, "*", "<xsl:variable name=\"v\"/>"), PublicAndPrivate);

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
    }

    [Test]
    public async Task PackageWhoseNameDiffersFromTheRequestedOne_IsInvalid()
    {
        var files = new InMemoryResourceResolver().Add(
            "file:///pkg0.xsl",
            Encoding.UTF8.GetBytes(Package("urn:pkg:other", "1", Fn("one", "public", "1")))
        );
        var packages = new Packages();
        packages.Add(Lib, "1", "pkg0.xsl");
        var builder = PipelineFixture.Builder(
            Principal(Use(Lib)).Replace("$TEST$", "true()", StringComparison.Ordinal)
        );

        var failure = Capture(() => _ = builder.WithResolver(files).WithPackageResolver(packages).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    public async Task CandidateWithANonNumericVersion_IsAnError()
    {
        var files = new InMemoryResourceResolver().Add(
            "file:///pkg0.xsl",
            Encoding.UTF8.GetBytes(Package(Lib, "1", Fn("one", "public", "1")))
        );
        var packages = new Packages();
        packages.Add(Lib, "1.x", "pkg0.xsl");
        var builder = PipelineFixture.Builder(
            Principal(Use(Lib)).Replace("$TEST$", "true()", StringComparison.Ordinal)
        );

        var failure = Capture(() => _ = builder.WithResolver(files).WithPackageResolver(packages).BuildNow());

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task SamePackageUsedTwice_IsLoadedOnce() =>
        await AssertPasses(Build("f:pub(2) = 21", Use(Lib) + Use(Lib, "1.*"), PublicAndPrivate));

    private const string Comma = "<xsl:decimal-format decimal-separator=\",\" grouping-separator=\".\"/>";

    private const string Format = "<xsl:param name=\"x\"/><xsl:sequence select=\"format-number(1.5, '0,0')\"/>";

    [Test]
    public async Task DecimalFormatOfAPackage_IsUsedByTheComponentsOfThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(1) = '1,5'",
                Use(Lib),
                (Lib, "1.0", Comma + $"<xsl:function name=\"f:pub\" visibility=\"public\">{Format}</xsl:function>")
            )
        );

    [Test]
    public async Task DecimalFormatOfAPackage_IsNotUsedByTheUsingModule() =>
        await AssertPasses(
            Build(
                "f:pub(1) = '1,5' and f:own(1) = '1.5'",
                Use(Lib)
                    + $"<xsl:function name=\"f:own\">{Format.Replace("0,0", "0.0", StringComparison.Ordinal)}</xsl:function>",
                (Lib, "1.0", Comma + $"<xsl:function name=\"f:pub\" visibility=\"public\">{Format}</xsl:function>")
            )
        );
}
