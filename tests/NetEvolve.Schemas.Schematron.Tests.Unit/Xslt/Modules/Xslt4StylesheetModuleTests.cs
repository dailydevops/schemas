namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Modules;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Diagnostics;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Modules.ModuleHarness;

/// <summary>
/// The stylesheet-level rules of XSLT 4.0 in the module linker under <c>xslt4</c> (#2908): duplicate <c>xsl:include</c>
/// declarations of one level are ignored, a module may be a simplified stylesheet, and the attributes
/// <c>fixed-namespaces</c> and <c>xpath-default-namespace="##any"</c> are rejected with an error that names them.
/// </summary>
public class Xslt4StylesheetModuleTests
{
    private const string Simplified = "<out xmlns=\"urn:o\">{.}</out>";

    [Test]
    public async Task Include_Duplicate_IsIgnoredUnderXslt4(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/x.xsl", Sheet(Decl("x")));

        var ok = harness.Link(Sheet(Include("x.xsl"), Decl("p"), Include("./x.xsl")), xslt4: true);

        await Assert.That(ok).IsTrue();
        await Assert.That(Describe(harness.Set)).IsEqualTo("x@1,p@1");
    }

    [Test]
    public async Task Include_Duplicate_IsKeptUnderXslt3(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/x.xsl", Sheet(Decl("x")));

        var ok = harness.Link(Sheet(Include("x.xsl"), Include("./x.xsl")));

        await Assert.That(ok).IsTrue();
        await Assert.That(Describe(harness.Set)).IsEqualTo("x@1,x@1");
    }

    [Test]
    public async Task Include_OfTheModuleThatOpensTheLevel_IsIgnoredUnderXslt4(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/a.xsl", Sheet(Decl("a"), Include("main.xsl")));

        var ok = harness.Link(Sheet(Include("a.xsl"), Decl("p")), xslt4: true);

        await Assert.That(ok).IsTrue();
        await Assert.That(Describe(harness.Set)).IsEqualTo("a@1,p@1");
    }

    [Test]
    public async Task Include_OfTheSameModuleAtAnotherLevel_IsKeptUnderXslt4(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness
            .Files.Add("file:///m/x.xsl", Sheet(Decl("x")))
            .Add("file:///m/a.xsl", Sheet(Include("x.xsl"), Decl("a")));

        var ok = harness.Link(Sheet(Import("a.xsl"), Include("x.xsl")), xslt4: true);

        await Assert.That(ok).IsTrue();
        await Assert.That(Describe(harness.Set)).IsEqualTo("x@1,a@1,x@2");
    }

    [Test]
    public async Task Module_Simplified_IsOneTemplateRuleMatchingAnyItemWithExpandTextUnderXslt4(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/s.xsl", Simplified);

        var ok = harness.Link(Sheet(Include("s.xsl")), xslt4: true);

        await Assert.That(ok).IsTrue();
        await Assert.That(harness.Set.Declarations.Count).IsEqualTo(1);
        var template = harness.Set.Declarations[0].Element;
        await Assert.That(XsltElementReader.IsXslt(template.Node, "template")).IsTrue();
        _ = XsltElementReader.TryGetAttribute(template, "match", out var match);
        await Assert.That(match).IsEqualTo(".");
        _ = XsltElementReader.TryGetAttribute(template, "expand-text", out var expand);
        await Assert.That(expand).IsEqualTo("yes");
    }

    [Test]
    public async Task Module_SimplifiedWithAnInstructionAsRoot_IsAcceptedUnderXslt4(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/s.xsl", $"<xsl:sequence xmlns:xsl=\"{Xslt}\" select=\"1\"/>");

        var ok = harness.Link(Sheet(Include("s.xsl")), xslt4: true);

        await Assert.That(ok).IsTrue();
        await Assert.That(harness.Set.Declarations.Count).IsEqualTo(1);
        await Assert.That(XsltElementReader.IsXslt(harness.Set.Declarations[0].Element.Node, "template")).IsTrue();
    }

    [Test]
    public async Task Module_Simplified_IsRejectedUnderXslt3(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add("file:///m/s.xsl", Simplified);

        var ok = harness.Link(Sheet(Include("s.xsl")));

        await Assert.That(ok).IsFalse();
        await Assert.That(harness.Problems.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.ModuleInvalid);
    }

    [Test]
    [Arguments("fixed-namespaces=\"xs\"", "fixed-namespaces")]
    [Arguments("xpath-default-namespace=\"##any\"", "xpath-default-namespace")]
    public async Task Module_AttributeNotRead_IsRejectedUnderXslt4WithAnErrorThatNamesIt(
        string attribute,
        string name,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add(
            "file:///m/x.xsl",
            $"<xsl:stylesheet xmlns:xsl=\"{Xslt}\" version=\"4.0\" {attribute}>\n{Decl("x")}\n</xsl:stylesheet>"
        );

        var ok = harness.Link(Sheet(Include("x.xsl")), xslt4: true);

        await Assert.That(ok).IsFalse();
        var problem = harness.Problems.Problems[0];
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(problem.Message).Contains($"'{name}'");
    }

    [Test]
    public async Task Module_FixedNamespaces_IsIgnoredUnderXslt3(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var harness = new ModuleHarness();
        _ = harness.Files.Add(
            "file:///m/x.xsl",
            $"<xsl:stylesheet xmlns:xsl=\"{Xslt}\" version=\"3.0\" fixed-namespaces=\"xs\">\n{Decl("x")}\n</xsl:stylesheet>"
        );

        var ok = harness.Link(Sheet(Include("x.xsl")));

        await Assert.That(ok).IsTrue();
    }
}
