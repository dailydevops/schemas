namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;

/// <summary>
/// <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> in a used package are package-local (XSLT 3.0): they apply only to the documents that
/// the code of that package loads, never to the instance or to the documents of another module (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    private const string Codes = "file:///codes.xml";
    private const string StripAll = "<xsl:strip-space elements=\"*\"/>";

    // The loaded document has two whitespace-only text children below its root.
    private const string CodesText = "count(doc('" + Codes + "')/codes/text())";

    private static ISchematronValidator BuildWithCodes(string test, string principal, string package)
    {
        var builder = Builder(test, principal, out var packages, out var files, (Lib, "1.0", package));
        _ = files.Add(Codes, Encoding.UTF8.GetBytes("<codes> <c/> </codes>"));
        return builder.WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    [Test]
    public async Task StripSpace_InAPackage_StripsTheDocumentsThatThePackageLoads() =>
        await AssertPasses(BuildWithCodes("f:pub(1) = 0", Use(Lib), StripAll + Fn("pub", "public", CodesText)));

    [Test]
    public async Task StripSpace_InAPackage_DoesNotStripTheDocumentsOfThePrincipal() =>
        await AssertPasses(
            BuildWithCodes($"{CodesText} = 2 and f:pub(1) = 0", Use(Lib), StripAll + Fn("pub", "public", CodesText))
        );

    [Test]
    public async Task StripSpace_InAPackage_DoesNotStripTheInstance()
    {
        var validator = BuildWithCodes("count(text()) = 1", Use(Lib), StripAll + Fn("pub", "public", "0"));

        await Assert.That(PipelineFixture.Validate(validator, "<a> </a>").IsValid).IsTrue();
    }

    [Test]
    public async Task StripSpace_InThePrincipal_DoesNotStripTheDocumentsOfAPackage() =>
        await AssertPasses(
            BuildWithCodes($"f:pub(1) = 2 and {CodesText} = 0", Use(Lib) + StripAll, Fn("pub", "public", CodesText))
        );

    [Test]
    public async Task PreserveSpace_InAPackage_OverridesOnlyThePackageTable() =>
        await AssertPasses(
            BuildWithCodes(
                $"f:pub(1) = 2 and {CodesText} = 0",
                Use(Lib) + StripAll,
                "<xsl:preserve-space elements=\"codes\"/>" + Fn("pub", "public", CodesText)
            )
        );
}
