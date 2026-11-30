namespace NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude;

using NetEvolve.Schemas.Schematron.Tests.Unit.Loading.Inclusion;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Loading.XInclude.XIncludeFixture;

/// <summary>The XInclude 1.0 rules for unused fallbacks, root includes, the accept attribute, and bad IRIs.</summary>
public class XIncludeRuleTests
{
    private static FakeResources Files() => new FakeResources().Add("file:///a/p.xml", "<p/>");

    [Test]
    public async Task FallbackInsideAnUnusedFallback_IsNotAnError()
    {
        var xml = Doc(Inc("p.xml", string.Empty, Fallback(Fallback(string.Empty))));

        var outcome = Run(xml, Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Problems.Count).IsEqualTo(0);
    }

    [Test]
    public async Task IncludeAsTheDocumentElement_ReplacesItWithTheRootOfTheResource()
    {
        var outcome = Run($"<xi:include xmlns:xi=\"{Xi}\" href=\"p.xml\"/>", Files());

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).IsEqualTo("<p base=\"p.xml\"></p>");
    }

    [Test]
    public async Task IncludeAsTheDocumentElementOfAnIncludedDocument_IsReplacedByTheRootOfTheResource()
    {
        var files = Files().Add("file:///a/lib.xml", $"<xi:include xmlns:xi=\"{Xi}\" href=\"p.xml\"/>");

        var outcome = Run(Doc(Inc("lib.xml")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(outcome.Text).Contains("<p ");
    }

    [Test]
    public async Task AcceptWithACharacterOutsideTheAsciiRange_IsFatalEvenWithAFallback()
    {
        var xml = Doc(Inc("p.xml", " accept=\"&#xA;\"", Fallback("<f/>")));

        var outcome = Run(xml, Files());

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task AcceptAndAcceptLanguage_ArePassedToTheResolver()
    {
        var files = Files();

        var outcome = Run(Doc(Inc("p.xml", " accept=\"text/xml\" accept-language=\"de, en;q=0.5\"")), files);

        await Assert.That(outcome.Ok).IsTrue();
        await Assert.That(files.Hints[0].Accept).IsEqualTo("text/xml");
        await Assert.That(files.Hints[0].AcceptLanguage).IsEqualTo("de, en;q=0.5");
    }

    [Test]
    public async Task WithoutAcceptAttributes_TheHintsAreNull()
    {
        var files = Files();

        _ = Run(Doc(Inc("p.xml")), files);

        await Assert.That(files.Hints[0].Accept).IsNull();
        await Assert.That(files.Hints[0].AcceptLanguage).IsNull();
    }

    [Test]
    public async Task AcceptLanguageWithACharacterOutsideTheAsciiRange_IsFatalEvenWithAFallback()
    {
        var xml = Doc(Inc("p.xml", " accept-language=\"&#xE4;\"", Fallback("<f/>")));

        var outcome = Run(xml, Files());

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(SchematronDiagnosticCodes.AttributeInvalid);
    }

    [Test]
    public async Task AcceptWithPrintableAscii_IsAccepted()
    {
        var outcome = Run(Doc(Inc("p.xml", " accept=\"text/xml, */*;q=0.1\"")), Files());

        await Assert.That(outcome.Ok).IsTrue();
    }

    [Test]
    [Arguments("http://example.com/a%5.html")]
    [Arguments("scheme://example.com/a%5.html")]
    public async Task HrefThatIsNotAnIri_IsFatalEvenWithAFallback(string href)
    {
        ArgumentNullException.ThrowIfNull(href);
        var outcome = Run(Doc(Inc(href, string.Empty, Fallback("<f/>"))), Files());

        await Assert.That(outcome.Ok).IsFalse();
        await Assert.That(outcome.Problems.Count).IsEqualTo(1);
        await Assert.That(outcome.Problems[0].Code).IsEqualTo(CoreDiagnosticCodes.ResourceReferenceInvalid);
    }
}
