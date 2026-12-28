namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary><c>xsl:include</c> and <c>xsl:import</c> inside a used package (#3096).</summary>
public partial class XsltUsePackageTests
{
    private static string Module(string body) =>
        $"<xsl:stylesheet version=\"3.0\" {Xsl} xmlns:f=\"urn:f\">{body}</xsl:stylesheet>";

    private static string Include(string href) => $"<xsl:include href=\"{href}\"/>";

    private static string Import(string href) => $"<xsl:import href=\"{href}\"/>";

    private static ISchematronValidator BuildModules(
        string test,
        string principal,
        string package,
        params (string Path, string Body)[] modules
    )
    {
        var builder = Builder(test, principal, out var packages, out var files, (Lib, "1.0", package));
        foreach (var (path, body) in modules)
        {
            _ = files.Add("file:///" + path, Encoding.UTF8.GetBytes(Module(body)));
        }

        return builder.WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    private static SchemaCompilationException FailModules(
        string test,
        string principal,
        string package,
        params (string Path, string Body)[] modules
    ) => Capture(() => _ = BuildModules(test, principal, package, modules));

    [Test]
    public async Task IncludedModule_DeclaresComponentsOfThePackage() =>
        await AssertPasses(
            BuildModules(
                "f:pub(2) = 21 and f:two() = 'T'",
                Use(Lib) + "<xsl:function name=\"f:two\"><xsl:call-template name=\"f:tpl\"/></xsl:function>",
                Include("a.xsl") + Fn("priv", "private", "$x * 10"),
                (
                    "a.xsl",
                    Fn("pub", "public", "f:priv($x) + 1")
                        + "<xsl:template name=\"f:tpl\" visibility=\"public\">T</xsl:template>"
                )
            )
        );

    [Test]
    public async Task IncludedModule_PrivateComponent_IsNotVisibleToTheUsingModule()
    {
        var failure = FailModules(
            "f:priv(2) = 20",
            Use(Lib),
            Include("a.xsl"),
            ("a.xsl", Fn("priv", "private", "$x * 10"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task RelativeReference_ResolvesAgainstTheIncludingModule() =>
        await AssertPasses(
            BuildModules(
                "f:pub(2) = 6",
                Use(Lib),
                Include("sub/a.xsl"),
                ("sub/a.xsl", Include("b.xsl")),
                ("sub/b.xsl", Fn("pub", "public", "$x * 3"))
            )
        );

    [Test]
    public async Task ImportingDeclaration_WinsOverTheImportedOne_WithItsVisibility() =>
        await AssertPasses(
            BuildModules(
                "f:pub(2) = 20 and f:g() = 'high'",
                Use(Lib),
                Import("a.xsl")
                    + Fn("pub", "public", "$x * 10")
                    + "<xsl:variable name=\"f:v\" select=\"'high'\"/><xsl:function name=\"f:g\" visibility=\"public\"><xsl:sequence select=\"$f:v\"/></xsl:function>",
                ("a.xsl", Fn("pub", "private", "$x") + "<xsl:variable name=\"f:v\" select=\"'low'\"/>")
            )
        );

    [Test]
    public async Task ImportingPrivateDeclaration_HidesTheImportedPublicOne()
    {
        var failure = FailModules(
            "true()",
            Use(Lib) + "<xsl:function name=\"f:via\"><xsl:sequence select=\"f:pub(1)\"/></xsl:function>",
            Import("a.xsl") + Fn("pub", "private", "$x"),
            ("a.xsl", Fn("pub", "public", "$x * 2"))
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Override_ReachesTheHighestPrecedenceDeclarationThroughOriginal()
    {
        var overriding =
            "<xsl:override><xsl:function name=\"f:pub\" visibility=\"public\"><xsl:param name=\"x\"/>"
            + "<xsl:sequence select=\"xsl:original($x) + 1\"/></xsl:function></xsl:override>";

        await AssertPasses(
            BuildModules(
                "f:pub(2) = 21",
                Use(Lib, "*", overriding),
                Import("a.xsl") + Fn("pub", "public", "$x * 10"),
                ("a.xsl", Fn("pub", "public", "$x"))
            )
        );
    }

    [Test]
    public async Task ModuleSharedByTheSchemaAndThePackage_IsLinkedForBoth() =>
        await AssertPasses(
            BuildModules(
                "f:h() = 1 and f:pub() = 1",
                Include("common.xsl") + Use(Lib),
                Include("common.xsl")
                    + "<xsl:function name=\"f:pub\" visibility=\"public\"><xsl:sequence select=\"f:h()\"/></xsl:function>",
                ("common.xsl", "<xsl:function name=\"f:h\"><xsl:sequence select=\"1\"/></xsl:function>")
            )
        );

    [Test]
    public async Task UsePackage_InAnIncludedModuleOfAPackage_IsLinked()
    {
        var builder = Builder(
            "f:pub(2) = 5",
            Use(Lib),
            out var packages,
            out var files,
            (Lib, "1.0", Include("a.xsl")),
            ("urn:pkg:inner", "1.0", Fn("inner", "public", "$x * 2"))
        );
        _ = files.Add(
            "file:///a.xsl",
            Encoding.UTF8.GetBytes(Module(Use("urn:pkg:inner") + Fn("pub", "public", "f:inner($x) + 1")))
        );

        await AssertPasses(builder.WithResolver(files).WithPackageResolver(packages).BuildNow());
    }

    [Test]
    public async Task MissingModule_FailsTheBuild()
    {
        var failure = FailModules("true()", Use(Lib), Include("missing.xsl"));

        await Assert
            .That(failure.Issues.Any(i => i.Message.Contains("missing.xsl", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task IncludeCycleInsideAPackage_IsAnError()
    {
        var failure = FailModules("true()", Use(Lib), Include("a.xsl"), ("a.xsl", Include("a.xsl")));

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.IncludeCycle)).IsTrue();
    }

    [Test]
    public async Task Expose_InAnIncludedModule_IsAnError()
    {
        var failure = FailModules(
            "true()",
            Use(Lib),
            Include("a.xsl"),
            ("a.xsl", "<xsl:expose component=\"function\" names=\"*\" visibility=\"public\"/>")
        );

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.ElementMisplaced)).IsTrue();
    }
}
