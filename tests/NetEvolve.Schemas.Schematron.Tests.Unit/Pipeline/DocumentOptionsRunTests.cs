namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The option arities of <c>fn:doc</c> and <c>document()</c> under <c>xslt4</c> (#2986, slice 5); <c>xslt3</c> is unchanged.</summary>
public class DocumentOptionsRunTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Schema = "file:///schemas/rules.sch";
    private const string Codes = "<codes> <c>A</c> <c>B</c> </codes>";
    private const string Instance = "<doc><sub/></doc>";
    private const string IncludeRoot =
        "<r xmlns:xi=\"http://www.w3.org/2001/XInclude\"><xi:include href=\"part.xml\"/></r>";

    private static FakeResources Files() =>
        new FakeResources()
            .Add("file:///schemas/codes.xml", Codes)
            .Add("file:///schemas/root.xml", IncludeRoot)
            .Add("file:///schemas/part.xml", "<p>inc</p>")
            .Add("http://other.example/dir/data.xml", "<d>other</d>");

    private static ValidationResult Run(string test, FakeResources files, string binding = "xslt4")
    {
        var builder = SchemaValidator
            .ForSchematron(
                Wrap(
                    $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
                ),
                Schema
            )
            .WithResolver(files);
        return Validate(builder.Build(), Instance);
    }

    [Test]
    public async Task Doc_WithOptions_ResolvesAgainstTheSchemaBaseAndAppliesStripSpace()
    {
        var files = Files();

        var result = Run(
            "count(doc('codes.xml', map{'strip-space': 'all'})/codes/text()) = 0"
                + " and count(doc('codes.xml', map{'strip-space': 'none'})/codes/text()) = 3",
            files
        );

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(files.Requests.Distinct()).IsEquivalentTo(["file:///schemas/codes.xml"]);
    }

    [Test]
    public async Task Document_WithAnOptionMap_AppliesTheOptions()
    {
        var result = Run(
            "count(document('codes.xml', map{'strip-space': 'all'})/codes/text()) = 0"
                + " and not(document('codes.xml', map{'strip-space': 'all'}) is document('codes.xml'))",
            Files()
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Document_WithTheBaseUriOption_ResolvesAgainstIt()
    {
        var files = Files();

        var result = Run("document('data.xml', map{'base-uri': 'http://other.example/dir/x.xml'})/d = 'other'", files);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(files.Requests.Single()).IsEqualTo("http://other.example/dir/data.xml");
    }

    [Test]
    public async Task Document_WithAnEmptyOptionArgument_LoadsLikeTheOneArgumentForm()
    {
        var result = Run("document('codes.xml', ()) is document('codes.xml')", Files());

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Document_WithAnOptionMap_AppliesItToEveryReference()
    {
        var result = Run(
            "count(document(('codes.xml', 'codes.xml', 'part.xml'), map{'strip-space': 'all'})) = 2",
            Files()
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Document_WithXIncludeAndTrustExternal_MergesTheTarget()
    {
        var files = Files();

        var result = Run("document('root.xml', map{'xinclude': true(), 'trust-external': true()})/r/p = 'inc'", files);

        await Assert.That(result.IsValid).IsTrue();
        await Assert.That(files.Requests).Contains("file:///schemas/part.xml");
    }

    [Test]
    public async Task Document_WithXIncludeWithoutTrustExternal_IsXTRE1160AndNeverRequestsTheTarget()
    {
        var files = Files();

        var result = Run("exists(document('root.xml', map{'xinclude': true()}))", files);

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XTRE1160");
        await Assert.That(files.Requests).DoesNotContain("file:///schemas/part.xml");
    }

    [Test]
    public async Task Document_WithAnInvalidOption_IsXPTY0004()
    {
        var result = Run("exists(document('codes.xml', map{'strip-space': 'sometimes'}))", Files());

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XPTY0004");
    }

    [Test]
    public async Task Document_WithTheBaseNodeAsSecondArgument_StillWorksUnderXslt4()
    {
        var result = Run("exists(document('http://other.example/dir/data.xml', .))", Files());

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task Document_UnderXslt3_StillTakesOnlyANodeAsSecondArgument()
    {
        var result = Run("exists(document('http://other.example/dir/data.xml', .))", Files(), "xslt3");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("xslt3")]
    [Arguments("xslt4")]
    public async Task UnparsedText_ResolvesAgainstTheSchemaBase_UnderXslt3AndXslt4(string binding)
    {
        var files = Files().Add("file:///schemas/note.txt", "hello");

        var result = Run(
            "unparsed-text('note.txt') = 'hello' and unparsed-text-available('note.txt')"
                + " and not(unparsed-text-available('missing.txt'))",
            files,
            binding
        );

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("xslt3")]
    [Arguments("xslt4")]
    public async Task UnparsedText_OfAMissingResource_RaisesTheSameErrorUnderXslt3AndXslt4(string binding)
    {
        var result = Run("unparsed-text('missing.txt') = 'x'", Files(), binding);

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("FOUT1170");
    }

    [Test]
    public async Task Doc_TwoArguments_AreNotAvailableUnderXslt3()
    {
        var failure = Assert.Throws<SchemaCompilationException>(() =>
            Run("exists(doc('codes.xml', ()))", Files(), "xslt3")
        );

        await Assert.That(failure.Message).Contains("NES3202");
    }
}
