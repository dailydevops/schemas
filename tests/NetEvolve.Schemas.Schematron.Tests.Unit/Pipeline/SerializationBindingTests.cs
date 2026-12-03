namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The parse-and-ignore behavior of <c>xsl:output</c> and <c>xsl:character-map</c> (#33, maintainer decision of 2026-12-01) under both
/// XSLT bindings, with the attribute values, the stylesheet modules, and the proof that no declaration changes the validation result.
/// </summary>
public class SerializationBindingTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Rule =
        "<pattern id=\"p\"><rule context=\"a\"><assert test=\"@b\">Failed.</assert></rule></pattern>";

    private static string Principal(string binding, string declarations) =>
        Wrap(declarations + Rule, $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\"");

    [Test]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task Declarations_BothBindings_BuildAndLeaveTheResultUntouched(string binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        const string declarations =
            "<xsl:output method=\"xml\" indent=\"yes\"/><xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"b\"/></xsl:character-map>";

        var plain = Validate(Build(Principal(binding, string.Empty)), "<a/>");
        var declared = Validate(Build(Principal(binding, declarations)), "<a/>");

        await Assert.That(declared.IsValid).IsEqualTo(plain.IsValid);
        await Assert.That(declared.Issues.Select(i => i.Message)).IsEquivalentTo(plain.Issues.Select(i => i.Message));
        await Assert.That(Validate(Build(Principal(binding, declarations)), "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("xslt2", "xml")]
    [Arguments("xslt2", "html")]
    [Arguments("xslt2", "xhtml")]
    [Arguments("xslt2", "text")]
    [Arguments("xslt3", "json")]
    [Arguments("xslt3", "adaptive")]
    [Arguments("xslt3", " xml ")]
    public async Task Output_StandardMethod_IsAccepted(string binding, string method)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(method);

        var validator = Build(Principal(binding, $"<xsl:output method=\"{method}\"/>"));

        await Assert.That(Validate(validator, "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("xslt2", "yes")]
    [Arguments("xslt2", "no")]
    [Arguments("xslt3", "true")]
    [Arguments("xslt3", "false")]
    [Arguments("xslt3", "1")]
    [Arguments("xslt3", "0")]
    [Arguments("xslt3", " yes ")]
    public async Task Output_BooleanValue_IsAccepted(string binding, string value)
    {
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(value);

        var declaration =
            $"<xsl:output byte-order-mark=\"{value}\" escape-uri-attributes=\"{value}\" include-content-type=\"{value}\" indent=\"{value}\" omit-xml-declaration=\"{value}\" undeclare-prefixes=\"{value}\" standalone=\"{value}\"/>";

        await Assert.That(Validate(Build(Principal(binding, declaration)), "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("byte-order-mark")]
    [Arguments("escape-uri-attributes")]
    [Arguments("include-content-type")]
    [Arguments("indent")]
    [Arguments("omit-xml-declaration")]
    [Arguments("undeclare-prefixes")]
    [Arguments("standalone")]
    public async Task Output_MalformedBoolean_IsXtse0020UnderBothBindings(string attribute)
    {
        ArgumentNullException.ThrowIfNull(attribute);

        foreach (var binding in new[] { "xslt2", "xslt3" })
        {
            var failure = BuildFailure(Principal(binding, $"<xsl:output {attribute}=\"omit-not\"/>"));

            await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0020")).IsTrue();
            await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.XsltUnsupported)).IsFalse();
        }
    }

    [Test]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task Output_OmitIsOnlyAStandaloneValue(string binding)
    {
        ArgumentNullException.ThrowIfNull(binding);

        var failure = BuildFailure(Principal(binding, "<xsl:output indent=\"omit\"/>"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0020")).IsTrue();
    }

    [Test]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task Output_MalformedQNames_AreReportedUnderBothBindings(string binding)
    {
        ArgumentNullException.ThrowIfNull(binding);

        var badMethod = BuildFailure(Principal(binding, "<xsl:output method=\"zz:custom\"/>"));
        var badMaps = BuildFailure(Principal(binding, "<xsl:output use-character-maps=\"f:ok 1bad\"/>"));
        var badName = BuildFailure(Principal(binding, "<xsl:character-map name=\"zz:m\"/>"));

        await Assert.That(badMethod.Issues.Any(i => i.Constraint == "XTSE0280")).IsTrue();
        await Assert.That(badMaps.Issues.Any(i => i.Constraint == "XTSE0020")).IsTrue();
        await Assert.That(badName.Issues.Any(i => i.Constraint == "XTSE0280")).IsTrue();
    }

    [Test]
    public async Task Output_RepeatedDeclarations_AreAcceptedAndIgnored()
    {
        const string declarations =
            "<xsl:output method=\"xml\"/><xsl:output method=\"text\"/><xsl:output name=\"f:o\"/><xsl:output name=\"f:o\" indent=\"yes\"/>"
            + "<xsl:character-map name=\"m\"/><xsl:character-map name=\"m\"/>";

        var validator = Build(Principal("xslt3", declarations));

        await Assert.That(Validate(validator, "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"&#x1F600;\" string=\"x\"/></xsl:character-map>"
    )]
    [Arguments("<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"\"/></xsl:character-map>")]
    [Arguments(
        "<xsl:character-map name=\"m\"> <xsl:output-character character=\"a\" string=\"x\"/> <xsl:output-character character=\"b\" string=\"y\"/> </xsl:character-map>"
    )]
    [Arguments(
        "<xsl:character-map name=\"m\"><!-- note --><xsl:output-character character=\"a\" string=\"x\"/></xsl:character-map>"
    )]
    public async Task CharacterMap_ValidContent_IsAccepted(string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        foreach (var binding in new[] { "xslt2", "xslt3" })
        {
            await Assert.That(Validate(Build(Principal(binding, declaration)), "<a b=\"1\"/>").IsValid).IsTrue();
        }
    }

    [Test]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"&#xD83D;\" string=\"x\"/></xsl:character-map>"
    )]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"&#x1F600;&#x1F601;\" string=\"x\"/></xsl:character-map>"
    )]
    [Arguments(
        "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"x\"><xsl:text/></xsl:output-character></xsl:character-map>"
    )]
    public async Task CharacterMap_MalformedContent_FailsTheBuildUnderBothBindings(string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);

        foreach (var binding in new[] { "xslt2", "xslt3" })
        {
            var failure = BuildFailure(Principal(binding, declaration));

            await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        }
    }

    [Test]
    [Arguments("<xsl:output-character character=\"a\" string=\"x\"><xsl:text/></xsl:output-character>")]
    [Arguments("<xsl:output-character character=\"a\" string=\"x\">text</xsl:output-character>")]
    public async Task OutputCharacter_WithContent_IsXtse0260(string child)
    {
        ArgumentNullException.ThrowIfNull(child);

        var failure = BuildFailure(Principal("xslt3", $"<xsl:character-map name=\"m\">{child}</xsl:character-map>"));

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0260")).IsTrue();
    }

    [Test]
    public async Task OutputCharacter_WhitespaceContent_IsAccepted()
    {
        var declaration =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"x\"> <!-- c --> </xsl:output-character></xsl:character-map>";

        await Assert.That(Validate(Build(Principal("xslt3", declaration)), "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    public async Task CharacterMap_SameCharacterInTwoMaps_IsNotADuplicate()
    {
        const string declaration =
            "<xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"x\"/></xsl:character-map>"
            + "<xsl:character-map name=\"n\"><xsl:output-character character=\"a\" string=\"y\"/></xsl:character-map>";

        await Assert.That(Validate(Build(Principal("xslt3", declaration)), "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("xslt2")]
    [Arguments("xslt3")]
    public async Task Declarations_InAnImportedStylesheet_AreParsedAndIgnored(string binding)
    {
        ArgumentNullException.ThrowIfNull(binding);
        var resolver = new InMemoryResourceResolver();
        _ = resolver.Add(
            "file:///lib.xsl",
            Encoding.UTF8.GetBytes(
                $"<xsl:stylesheet version=\"2.0\" {Xsl}><xsl:output method=\"xml\"/><xsl:character-map name=\"m\"><xsl:output-character character=\"a\" string=\"b\"/></xsl:character-map></xsl:stylesheet>"
            )
        );

        var validator = Builder(Principal(binding, "<xsl:import href=\"lib.xsl\"/>")).WithResolver(resolver).BuildNow();

        await Assert.That(Validate(validator, "<a b=\"1\"/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Output_InAnImportedStylesheetWithAnError_FailsTheBuild()
    {
        var resolver = new InMemoryResourceResolver();
        _ = resolver.Add(
            "file:///lib.xsl",
            Encoding.UTF8.GetBytes(
                $"<xsl:stylesheet version=\"2.0\" {Xsl}><xsl:output indent=\"maybe\"/></xsl:stylesheet>"
            )
        );

        var failure = Capture(() =>
            _ = Builder(Principal("xslt2", "<xsl:import href=\"lib.xsl\"/>")).WithResolver(resolver).BuildNow()
        );

        await Assert.That(failure.Issues.Any(i => i.Constraint == "XTSE0020")).IsTrue();
    }

    [Test]
    public async Task Output_InsideATemplateBody_IsNotADeclaration()
    {
        var failure = BuildFailure(
            Principal("xslt2", "<xsl:function name=\"f:x\"><xsl:output method=\"xml\"/></xsl:function>")
        );

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
