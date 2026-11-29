namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> apply to the documents that <c>document()</c> and <c>doc()</c> load (XSLT 2.0
/// section 4.3, #1531): a rule sees the same tree for a loaded document as for the instance, and one URI stays one node.
/// </summary>
public class DocumentFunctionWhitespaceTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Schema = "file:///schemas/rules.sch";
    private const string Loaded = "<codes> <c> </c> <d> x </d> </codes>";
    private const string Instance = "<doc/>";

    private static ISchematronValidator Validator(string declarations, string test)
    {
        var files = new FakeResources().Add("file:///schemas/codes.xml", Loaded);
        return SchemaValidator
            .ForSchematron(
                Wrap(
                    declarations
                        + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl}"
                ),
                Schema
            )
            .WithResolver(files)
            .Build();
    }

    [Test]
    [Arguments("document('codes.xml')")]
    [Arguments("doc('codes.xml')")]
    public async Task WithoutADeclaration_TheLoadedDocumentKeepsEveryTextNode(string load) =>
        await Assert
            .That(
                Validate(
                        Validator(
                            string.Empty,
                            $"count({load}/codes/text()) = 3 and count({load}/codes/c/text()) = 1"
                        ),
                        Instance
                    )
                    .IsValid
            )
            .IsTrue();

    [Test]
    [Arguments("document('codes.xml')")]
    [Arguments("doc('codes.xml')")]
    public async Task StripSpace_RemovesTheWhitespaceOnlyNodesOfTheLoadedDocument(string load) =>
        await Assert
            .That(
                Validate(
                        Validator(
                            "<xsl:strip-space elements=\"*\"/>",
                            $"count({load}/codes/text()) = 0 and count({load}/codes/c/text()) = 0 and {load}/codes/d/text() = ' x '"
                        ),
                        Instance
                    )
                    .IsValid
            )
            .IsTrue();

    [Test]
    public async Task PreserveSpace_KeepsTheTextOfThePreservedElementOfTheLoadedDocument() =>
        await Assert
            .That(
                Validate(
                        Validator(
                            "<xsl:strip-space elements=\"*\"/><xsl:preserve-space elements=\"c\"/>",
                            "count(doc('codes.xml')/codes/text()) = 0 and count(doc('codes.xml')/codes/c/text()) = 1"
                        ),
                        Instance
                    )
                    .IsValid
            )
            .IsTrue();

    [Test]
    public async Task StripSpace_TheSameUriStaysTheSameNodeAcrossDocumentAndDoc() =>
        await Assert
            .That(
                Validate(
                        Validator(
                            "<xsl:strip-space elements=\"*\"/>",
                            "document('codes.xml')/codes is doc('codes.xml')/codes and count(doc('codes.xml')/codes/text()) = 0"
                        ),
                        Instance
                    )
                    .IsValid
            )
            .IsTrue();
}
