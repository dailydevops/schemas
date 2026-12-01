namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:source-document</c> (XSLT 3.0 section 18.1), the non-streaming slice (#31): the document is loaded through the resolver like
/// <c>doc()</c> and is the context item of the body.
/// </summary>
public class SourceDocumentTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private const string Functions =
        "<xsl:function name=\"f:sum\" as=\"xs:string*\"><xsl:param name=\"uri\"/>"
        + "<xsl:source-document href=\"{$uri}\" streamable=\"yes\"><xsl:sequence select=\"string(sum(list/i))\"/></xsl:source-document></xsl:function>"
        + "<xsl:function name=\"f:named\" as=\"xs:string*\">"
        + "<xsl:source-document href=\"{'a'}.xml\"><xsl:sequence select=\"string(count(list/i))\"/></xsl:source-document></xsl:function>"
        + "<xsl:function name=\"f:plain\" as=\"xs:string*\">"
        + "<xsl:source-document href=\"b.xml\"><xsl:sequence select=\"string(count(list/i))\"/></xsl:source-document></xsl:function>"
        + "<xsl:function name=\"f:apos\" as=\"xs:string*\">"
        + "<xsl:source-document href=\"it's.xml\"><xsl:sequence select=\"string(count(list/i))\"/></xsl:source-document></xsl:function>";

    private static ISchematronValidator Inline(string test, IResourceResolver? resolver = null) =>
        Builder(
                Wrap(
                    "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                        + Functions
                        + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"xslt3\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
                ),
                "file:///schemas/source.sch"
            )
            .WithResolver(resolver ?? DenyAllResourceResolver.Instance)
            .BuildNow();

    private static InMemoryResourceResolver Lists() =>
        new InMemoryResourceResolver()
            .Add("file:///schemas/a.xml", Encoding.UTF8.GetBytes("<list><i>1</i><i>3</i></list>"))
            .Add("file:///schemas/b.xml", Encoding.UTF8.GetBytes("<list><i>2</i><i>3</i><i>10</i></list>"));

    [Test]
    [Arguments("f:sum('a.xml') = '4'")]
    [Arguments("f:sum('file:///schemas/b.xml') = '15'")]
    [Arguments("f:named() = '2'")]
    [Arguments("f:plain() = '3'")]
    public async Task SourceDocument_LoadsTheDocumentAsTheContextItem(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var result = Validate(Inline(test, Lists()), "<doc/>");

        await Assert.That(result.IsValid).IsTrue().Because(test);
    }

    [Test]
    public async Task SourceDocument_UnderTheDefaultResolver_IsAnEvaluationError()
    {
        var result = Validate(Inline("f:sum('a.xml') = '4'"), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationFailed);
    }

    [Test]
    public async Task SourceDocument_OfAnUnknownDocument_IsAnEvaluationError()
    {
        var result = Validate(Inline("f:sum('missing.xml') = '0'", Lists()), "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    public async Task SourceDocument_WithoutHref_IsAnError() =>
        await Assert
            .That(BuildFailure(Compile("xslt3", string.Empty)).Issues[0].Code)
            .IsEqualTo(SchematronDiagnosticCodes.AttributeMissing);

    [Test]
    [Arguments("xslt3", "href=\"a.xml\" use-accumulators=\"x\"")]
    [Arguments("xslt3", "href=\"a.xml\" validation=\"strict\"")]
    [Arguments("xslt3", "href=\"a.xml\" type=\"xs:string\"")]
    [Arguments("xslt2", "href=\"a.xml\"")]
    public async Task SourceDocument_Unsupported_IsTheUnsupportedConstructError(string binding, string attributes)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(attributes);

        await Assert
            .That(BuildFailure(Compile(binding, attributes)).Issues[0].Code)
            .IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    [Arguments("a}.xml", "right curly bracket")]
    [Arguments("a}", "right curly bracket")]
    [Arguments("{", "left curly bracket")]
    [Arguments("{a.xml", "left curly bracket")]
    [Arguments("{'a.xml", "left curly bracket")]
    public async Task SourceDocument_WithAMalformedHref_IsAStaticError(string href, string constraint)
    {
        ArgumentNullException.ThrowIfNull(href);
        ArgumentNullException.ThrowIfNull(constraint);

        var failure = BuildFailure(Compile("xslt3", $"href=\"{href}\""));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
        await Assert.That(failure.Issues[0].Message).Contains(constraint);
    }

    [Test]
    [Arguments("x{{y}}.xml")]
    [Arguments("it's.xml")]
    [Arguments("it's{'a'}'.xml")]
    public async Task SourceDocument_WithEscapedBracesOrApostrophes_Compiles(
        string href,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(href);

        await Assert
            .That(await Builder(Compile("xslt3", $"href=\"{href}\"")).BuildAsync(cancellationToken))
            .IsNotNull();
    }

    [Test]
    public async Task SourceDocument_WithAnApostropheInTheHref_LoadsTheDocument()
    {
        var resolver = new InMemoryResourceResolver().Add(
            "file:///schemas/it's.xml",
            Encoding.UTF8.GetBytes("<list><i>1</i></list>")
        );

        var result = Validate(Inline("f:apos() = '1'", resolver), "<doc/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    private static string Compile(string binding, string attributes) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/>"
                + $"<xsl:function name=\"f:m\" as=\"item()*\"><xsl:source-document {attributes}><xsl:sequence select=\".\"/></xsl:source-document></xsl:function>"
                + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"true()\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );
}
