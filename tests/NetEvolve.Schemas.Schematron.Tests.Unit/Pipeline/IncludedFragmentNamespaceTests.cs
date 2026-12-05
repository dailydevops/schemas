namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A fragment that an include or extends selects by <c>xml:id</c> keeps the <c>ns</c> declarations of its source document, and
/// the same prefix may map to different namespaces in different fragments of one schema (#2260).
/// </summary>
public class IncludedFragmentNamespaceTests
{
    private const string Ns = "http://example.com/ns";
    private const string Other = "http://example.com/other-ns";
    private const string Schema = "file:///schemas/rules.sch";
    private const string Instance = $"<root xmlns=\"{Ns}\"><element/></root>";

    private const string Library =
        "<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\">"
        + $"<ns prefix=\"ex\" uri=\"{Ns}\"/>"
        + "<pattern abstract=\"true\" xml:id=\"ap\" id=\"ap\"><rule context=\"/\"><report test=\"ex:root\">ap</report></rule></pattern>"
        + "<pattern xml:id=\"pat\" id=\"pat\"><rule context=\"/\" xml:id=\"rl\"><let name=\"n\" value=\"count(//ex:element)\"/>"
        + "<report test=\"count(//ex:element) = 1\" xml:id=\"rep\">found <value-of select=\"count(//ex:element)\"/></report>"
        + "<report test=\"$n = 1\">let</report><assert test=\"ex:missing\" xml:id=\"asr\">missing</assert></rule></pattern>"
        + "<rule abstract=\"true\" xml:id=\"abs\"><report test=\"ex:root\">abstract</report></rule>"
        + "</schema>";

    private static FakeResources Files() => new FakeResources().Add("file:///schemas/lib.sch", Library);

    private static ValidationResult Run(string body, FakeResources? files = null) =>
        Validate(
            Builder(Wrap(body, " schematronEdition=\"2025\""), Schema).WithResolver(files ?? Files()).Build(),
            Instance
        );

    [Test]
    public async Task Include_ReportFragment_UsesThePrefixOfItsSourceDocument()
    {
        var result = Run("<pattern id=\"p\"><rule context=\"/\"><include href=\"lib.sch#rep\"/></rule></pattern>");

        await Assert.That(result.Issues.Single().Message).IsEqualTo("found 1");
    }

    [Test]
    public async Task Include_RuleFragment_UsesThePrefixInContextLetTestAndMessage()
    {
        var result = Run("<pattern id=\"p\"><include href=\"lib.sch#rl\"/></pattern>");

        await Assert.That(result.Issues.Select(i => i.Message)).IsEquivalentTo(["found 1", "let", "missing"]);
    }

    [Test]
    public async Task Include_PatternFragment_UsesThePrefixOfItsSourceDocument()
    {
        var result = Run("<include href=\"lib.sch#pat\"/>");

        await Assert.That(result.Issues.Select(i => i.Message)).IsEquivalentTo(["found 1", "let", "missing"]);
    }

    [Test]
    public async Task Include_AbstractPatternFragment_UsesThePrefixOfItsSourceDocument()
    {
        var result = Run("<include href=\"lib.sch#ap\"/><pattern is-a=\"ap\" id=\"inst\"/>");

        await Assert.That(result.Issues.Single().Message).IsEqualTo("ap");
    }

    [Test]
    public async Task Extends_RuleFragment_RebindsAPrefixTheSchemaDeclaresDifferently()
    {
        var result = Run(
            $"<ns prefix=\"ex\" uri=\"{Other}\"/><pattern id=\"p\"><rule context=\"/\"><extends href=\"lib.sch#abs\"/><report test=\"ex:root\">own</report></rule></pattern>"
        );

        await Assert.That(result.Issues.Single().Message).IsEqualTo("abstract");
    }

    [Test]
    public async Task Include_OwnReportNextToAnIncludedFragment_KeepsTheSchemaBinding()
    {
        var result = Run(
            $"<ns prefix=\"ex\" uri=\"{Other}\"/><pattern id=\"p\"><rule context=\"/\"><include href=\"lib.sch#rep\"/><report test=\"ex:root\">own</report></rule></pattern>"
        );

        await Assert.That(result.Issues.Select(i => i.Message)).IsEquivalentTo(["found 1"]);
    }

    [Test]
    public async Task Include_FragmentOfALibrary_UsesThePrefixesOfTheSchema()
    {
        var files = new FakeResources().Add(
            "file:///schemas/lib2.sch",
            "<library xmlns=\"http://purl.oclc.org/dsdl/schematron\"><rule context=\"/\" xml:id=\"r\"><report test=\"ex:root\">library</report></rule></library>"
        );

        var result = Run(
            $"<ns prefix=\"ex\" uri=\"{Ns}\"/><pattern id=\"p\"><include href=\"lib2.sch#r\"/></pattern>",
            files
        );

        await Assert.That(result.Issues.Single().Message).IsEqualTo("library");
    }

    [Test]
    public async Task Include_FragmentOfASchemaWithAnIncompleteNs_IgnoresTheIncompleteDeclaration()
    {
        var files = new FakeResources().Add(
            "file:///schemas/lib3.sch",
            $"<schema xmlns=\"http://purl.oclc.org/dsdl/schematron\"><ns prefix=\"bad\"/><ns prefix=\"ex\" uri=\"{Ns}\"/><pattern><rule context=\"/\" xml:id=\"r\"><report test=\"ex:root\">kept</report></rule></pattern></schema>"
        );

        var result = Run("<pattern id=\"p\"><include href=\"lib3.sch#r\"/></pattern>", files);

        await Assert.That(result.Issues.Single().Message).IsEqualTo("kept");
    }
}
