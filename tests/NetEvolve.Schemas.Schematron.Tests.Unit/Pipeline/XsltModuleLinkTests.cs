namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Loading.Inclusion;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The XSLT modules of a schema are linked in the Resolve stage and compiled in the Compile stage (#832): <c>xsl:import</c> and
/// <c>xsl:include</c> are followed through the resolver, and the declarations of the modules no longer end the build.
/// </summary>
public class XsltModuleLinkTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Library =
        "<xsl:stylesheet version=\"2.0\" "
        + Xsl
        + " xmlns:f=\"urn:f\">"
        + "<xsl:key name=\"k\" match=\"a\" use=\"@id\"/>"
        + "<xsl:variable name=\"v\" select=\"1\"/>"
        + "<xsl:function name=\"f:twice\"><xsl:param name=\"x\"/><xsl:sequence select=\"$x * 2\"/></xsl:function>"
        + "</xsl:stylesheet>";

    private const string Pattern =
        "<pattern id=\"p\"><rule context=\"a\"><assert test=\"true()\">Never fails.</assert></rule></pattern>";

    private static InMemoryResourceResolver Resolver(string name, string content) =>
        new InMemoryResourceResolver().Add("file:///" + name, Encoding.UTF8.GetBytes(content));

    [Test]
    [Arguments("import")]
    [Arguments("include")]
    public async Task SchemaThatLinksALibrary_BuildsWithoutAnUnsupportedDeclaration(string kind)
    {
        var validator = Builder(Wrap("<xsl:" + kind + " " + Xsl + " href=\"lib.xsl\"/>" + Pattern))
            .WithResolver(Resolver("lib.xsl", Library))
            .BuildNow();

        await Assert.That(validator.Schema.Patterns.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("import")]
    [Arguments("include")]
    public async Task ReferenceWithAFalseUseWhen_IsNotLoaded(string kind)
    {
        var validator = Builder(
                Wrap("<xsl:" + kind + " " + Xsl + " href=\"missing.xsl\" use-when=\"false()\"/>" + Pattern)
            )
            .WithResolver(new InMemoryResourceResolver())
            .BuildNow();

        await Assert.That(validator.Schema.Patterns.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("import")]
    [Arguments("include")]
    public async Task ReferenceWithATrueUseWhen_IsLoaded(string kind)
    {
        var failure = Capture(() =>
            _ = Builder(Wrap("<xsl:" + kind + " " + Xsl + " href=\"missing.xsl\" use-when=\"true()\"/>" + Pattern))
                .WithResolver(new InMemoryResourceResolver())
                .BuildNow()
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
    }

    [Test]
    public async Task ExcludedImportAfterAnotherDeclaration_IsNotMisplaced()
    {
        var validator = Builder(
                Wrap(
                    "<xsl:variable "
                        + Xsl
                        + " name=\"v\" select=\"1\"/><xsl:import "
                        + Xsl
                        + " href=\"missing.xsl\" use-when=\"false()\"/>"
                        + Pattern
                )
            )
            .WithResolver(new InMemoryResourceResolver())
            .BuildNow();

        await Assert.That(validator.Schema.Patterns.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ReferenceWithAnInvalidUseWhen_ReportsTheCondition()
    {
        var failure = Capture(() =>
            _ = Builder(Wrap("<xsl:include " + Xsl + " href=\"missing.xsl\" use-when=\"1 +\"/>" + Pattern))
                .WithResolver(new InMemoryResourceResolver())
                .BuildNow()
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        await Assert.That(failure.Issues.Any(i => i.Code == CoreDiagnosticCodes.ResourceNotFound)).IsFalse();
    }

    [Test]
    public async Task ReferenceConditionOfAnUnregisteredBinding_IsNull()
    {
        var parsed = InclusionFixture.Parse(Wrap(Pattern, " queryBinding=\"bogus\""));

        await Assert.That(XsltDeclarations.ReferenceCondition(parsed.Schema)).IsNull();
    }

    [Test]
    public async Task ResolverWithoutAReferenceCondition_LoadsAnExcludedReference()
    {
        var parsed = InclusionFixture.Parse(
            Wrap("<xsl:include " + Xsl + " href=\"missing.xsl\" use-when=\"false()\"/>" + Pattern)
        );
        var problems = new FakeProblemSink();
        var loader = new ModuleLoader(new InMemoryResourceResolver(), ValidationLimits.Default);

        var ok = new ModelResolver(_ => null).TryResolve(parsed, loader, problems, out _);

        await Assert.That(ok).IsFalse();
        await Assert.That(problems.Problems.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
    }

    [Test]
    public async Task LinkedModuleThatTheResolverCannotFind_IsNotFound()
    {
        var failure = Capture(() =>
            _ = Builder(Wrap("<xsl:import " + Xsl + " href=\"missing.xsl\"/>" + Pattern))
                .WithResolver(new InMemoryResourceResolver())
                .BuildNow()
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(CoreDiagnosticCodes.ResourceNotFound);
    }

    [Test]
    public async Task UnregisteredDeclarationInALinkedModule_IsUnsupportedAtTheModule()
    {
        var module = "<xsl:stylesheet version=\"2.0\" " + Xsl + "><xsl:template match=\"/\"/></xsl:stylesheet>";

        var failure = Capture(() =>
            _ = Builder(Wrap("<xsl:import " + Xsl + " href=\"lib.xsl\"/>" + Pattern))
                .WithResolver(Resolver("lib.xsl", module))
                .BuildNow()
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues.Single().Location.Source).IsEqualTo("file:///lib.xsl");
    }
}
