namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:output</c>, <c>xsl:character-map</c>, and <c>xsl:output-character</c> (#33, XSLT 3.0 section 26): the declarations are parsed
/// and checked statically, then ignored, because no serialized result exists; their static errors fail the build.
/// </summary>
public class SerializationDeclarationTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Principal(string declarations) =>
        Wrap(
            declarations
                + "<pattern id=\"p\"><rule context=\"a\"><assert test=\"@b\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt2\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\""
        );

    [Test]
    [Arguments("<xsl:output/>")]
    [Arguments(
        "<xsl:output method=\"xml\" indent=\"yes\" omit-xml-declaration=\"no\" standalone=\"omit\" encoding=\"UTF-8\"/>"
    )]
    [Arguments("<xsl:output name=\"f:o\" method=\"f:custom\" use-character-maps=\"f:m\"/>")]
    [Arguments("<xsl:output method=\"html\" html-version=\"5\" byte-order-mark=\"true\"/>")]
    [Arguments("<xsl:character-map name=\"m\"/>")]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"&amp;#xA;\"/></xsl:character-map>"
    )]
    [Arguments(
        "<xsl:character-map name=\"f:m\" use-character-maps=\"f:n\"><xsl:output-character character=\"&#x1F600;\" string=\"x\"/></xsl:character-map>"
    )]
    public async Task Declaration_Valid_BuildsAndValidates(string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        var validator = Build(Principal(declaration));
        var result = Validate(validator, "<a b=\"1\"/>");

        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    [Arguments("<xsl:output method=\"json5\"/>", "XTSE1570")]
    [Arguments("<xsl:output indent=\"maybe\"/>", "XTSE0020")]
    [Arguments("<xsl:output allow-duplicate-names=\"maybe\"/>", "XTSE0020")]
    [Arguments("<xsl:output standalone=\"x\"/>", "XTSE0020")]
    [Arguments("<xsl:output name=\"1bad\"/>", "XTSE0020")]
    [Arguments("<xsl:output use-character-maps=\"zz:m\"/>", "XTSE0280")]
    [Arguments("<xsl:output><xsl:text/></xsl:output>", "XTSE0010")]
    [Arguments("<xsl:character-map/>", null)]
    [Arguments("<xsl:character-map name=\"m\"><xsl:output-character string=\"x\"/></xsl:character-map>", null)]
    [Arguments("<xsl:character-map name=\"m\"><xsl:output-character character=\"a\"/></xsl:character-map>", null)]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"ab\" string=\"x\"/></xsl:character-map>",
        "XTSE0020"
    )]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"\" string=\"x\"/></xsl:character-map>",
        "XTSE0020"
    )]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"x\"/><xsl:output-character character=\"a\" string=\"y\"/></xsl:character-map>",
        "XTSE1520"
    )]
    [Arguments("<xsl:character-map name=\"m\"><xsl:text/></xsl:character-map>", "XTSE0010")]
    [Arguments("<xsl:character-map name=\"m\">text</xsl:character-map>", "XTSE0010")]
    [Arguments("<xsl:character-map name=\"m\" use-character-maps=\"zz:n\"/>", "XTSE0280")]
    public async Task Declaration_Invalid_FailsTheBuild(string declaration, string? constraint)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        var failure = BuildFailure(Principal(declaration));

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsFalse();
        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        if (constraint is not null)
        {
            await Assert.That(failure.Issues.Any(i => i.Constraint == constraint)).IsTrue();
        }
    }

    [Test]
    public async Task OutputCharacter_OutsideACharacterMap_IsStillNotSupported()
    {
        var failure = BuildFailure(Principal("<xsl:output-character character=\"a\" string=\"b\"/>"));

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }
}
